using System.Text;
using CandidateRegistration.API.Data;
using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Models;
using CandidateRegistration.API.Validators;

namespace CandidateRegistration.API.Services;

public sealed class CandidateService(
    ICandidateStore store,
    IUploadStorage uploads,
    ICandidateValidator validator,
    IActivityService activity,
    TimeProvider timeProvider,
    ILogger<CandidateService> logger) : ICandidateService
{
    public async Task<CandidateResponseDto> RegisterAsync(CandidateCreateDto dto, CancellationToken cancellationToken)
    {
        dto = CandidateInputSanitizer.Sanitize(dto);

        var errors = await validator.ValidateAsync(dto, cancellationToken);
        if (errors.Count > 0)
        {
            logger.LogInformation("Registration rejected. Invalid fields: {Fields}", string.Join(", ", errors.Keys));
            await activity.RecordAsync(ActivityActions.RegistrationRefused,
                details: $"Not valid: {string.Join(", ", errors.Keys.Select(ToWords))}");
            throw new CandidateValidationException(errors);
        }

        string? resumePath = null;
        string? photoPath = null;
        try
        {
            resumePath = dto.Resume is null
                ? null
                : await uploads.SaveAsync(dto.Resume, UploadFolders.Resumes, cancellationToken);
            photoPath = dto.Photo is null
                ? null
                : await uploads.SaveAsync(dto.Photo, UploadFolders.Photos, cancellationToken);

            var saved = await store.AddAsync(ToCandidate(dto, resumePath, photoPath), cancellationToken);
            logger.LogInformation("Registered candidate {CandidateId}", saved.Id);
            await activity.RecordAsync(ActivityActions.Registered, saved.Id);
            return CandidateResponseDto.From(saved);
        }
        catch (Exception ex)
        {
            foreach (var path in new[] { resumePath, photoPath }.OfType<string>())
            {
                uploads.Delete(path);
            }

            if (ex is DuplicateCandidateException duplicate)
            {
                await activity.RecordAsync(ActivityActions.RegistrationRefused, details: duplicate switch
                {
                    { SameEmail: true, SameMobileNumber: true } => "Email address and mobile number already registered",
                    { SameEmail: true } => "Email address already registered",
                    _ => "Mobile number already registered",
                });
            }

            throw;
        }
    }

    public async Task<PagedResult<CandidateListItemDto>> SearchAsync(
        CandidateQuery query, CancellationToken cancellationToken)
    {
        IEnumerable<Candidate> candidates = await store.GetAllAsync(cancellationToken);

        if (query.Search?.Trim() is { Length: > 0 } search)
        {
            candidates = candidates.Where(c => Matches(c, search));
        }

        if (query.Status?.Trim() is { Length: > 0 } status)
        {
            candidates = candidates.Where(c => c.Status.Equals(status, StringComparison.OrdinalIgnoreCase));
        }

        if (query.SponsorshipRequired is { } sponsorshipRequired)
        {
            candidates = candidates.Where(c => c.SponsorshipRequired == sponsorshipRequired);
        }

        var matches = Sort(candidates, query).ToList();
        var pageSize = Math.Clamp(query.PageSize, 1, CandidateQuery.MaxPageSize);
        var page = Math.Max(query.Page, 1);
        var items = matches
            .Skip((int)Math.Min((page - 1L) * pageSize, int.MaxValue))
            .Take(pageSize)
            .Select(CandidateListItemDto.From)
            .ToList();

        return new PagedResult<CandidateListItemDto>(items, matches.Count, page, pageSize);
    }

    public async Task<CandidateResponseDto?> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { } candidate)
        {
            return null;
        }

        await activity.RecordAsync(ActivityActions.ViewedDetails, candidate.Id);
        return CandidateResponseDto.From(candidate);
    }

    public async Task<CandidateResponseDto?> SetStatusAsync(
        string id, string? status, CancellationToken cancellationToken)
    {
        if (status is null || !CandidateOptions.Statuses.Contains(status))
        {
            throw new CandidateValidationException(new Dictionary<string, string[]>
            {
                [nameof(CandidateStatusDto.Status)] =
                    [$"Status must be one of: {string.Join(", ", CandidateOptions.Statuses)}."],
            });
        }

        if (await store.SetStatusAsync(id, status, cancellationToken) is not { } before)
        {
            return null;
        }

        if (before.Status != status)
        {
            logger.LogInformation("Changed the status of candidate {CandidateId} to {Status}", before.Id, status);
            await activity.RecordAsync(ActivityActions.ChangedStatus, before.Id, $"{before.Status} to {status}");
        }

        return CandidateResponseDto.From(before with { Status = status });
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        if (await store.DeleteAsync(id, cancellationToken) is not { } candidate)
        {
            return false;
        }

        logger.LogInformation("Deleted candidate {CandidateId}", candidate.Id);
        await activity.RecordAsync(ActivityActions.DeletedCandidate, candidate.Id);
        foreach (var path in new[] { candidate.ResumePath, candidate.PhotoPath }.OfType<string>())
        {
            try
            {
                uploads.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The record is already gone, so asking the administrator to try again would not help.
                logger.LogError(ex, "A file of deleted candidate {CandidateId} must be removed by hand: {Path}",
                    candidate.Id, path);
            }
        }

        return true;
    }

    public async Task<CandidateFile?> GetResumeAsync(string id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not
            { ResumePath: { } path, ResumeFileName: { } fileName } candidate)
        {
            return null;
        }

        if (uploads.OpenRead(path) is not { } content)
        {
            logger.LogWarning("The resume file for candidate {CandidateId} is missing", id);
            return null;
        }

        await activity.RecordAsync(ActivityActions.DownloadedResume, candidate.Id);
        return new CandidateFile(content, CandidateValidator.ContentTypeOf(fileName), fileName);
    }

    public async Task<CandidateFile?> GetPhotoAsync(string id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { PhotoPath: { } path })
        {
            return null;
        }

        if (uploads.OpenRead(path) is not { } content)
        {
            logger.LogWarning("The photo of candidate {CandidateId} is missing", id);
            return null;
        }

        return new CandidateFile(content, CandidateValidator.ContentTypeOf(path), Path.GetFileName(path));
    }

    public async Task<bool> RecordIdCardDownloadAsync(string id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { } candidate)
        {
            return false;
        }

        await activity.RecordAsync(ActivityActions.DownloadedIdCard, candidate.Id);
        return true;
    }

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken)
    {
        var candidates = await store.GetAllAsync(cancellationToken);
        logger.LogInformation("Exported {Count} candidate(s)", candidates.Count);
        await activity.RecordAsync(ActivityActions.ExportedCandidates,
            details: candidates.Count == 1 ? "1 candidate" : $"{candidates.Count} candidates");
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(CandidateCsvMapper.ToExport(candidates))];
    }

    public async Task<CandidateStatisticsDto> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        var candidates = await store.GetAllAsync(cancellationToken);
        return new CandidateStatisticsDto(
            candidates.Count,
            candidates.Count(c => c.EmploymentStatus == CandidateOptions.CurrentlyEmployed),
            candidates.Count(c => c.EmploymentStatus == CandidateOptions.Unemployed),
            candidates.Count(c => c.NoticePeriod == CandidateOptions.ImmediateNotice));
    }

    private async Task<Candidate?> FindAsync(string id, CancellationToken cancellationToken) =>
        (await store.GetAllAsync(cancellationToken))
            .FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>"FirstName" becomes "First Name".</summary>
    private static string ToWords(string fieldName) =>
        string.Concat(fieldName.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {c}" : $"{c}"));

    private static bool Matches(Candidate c, string search) =>
        new[] { $"{c.FirstName} {c.LastName}", c.Email, c.CurrentCompany, c.CurrentJobTitle }
            .Any(value => value.Contains(search, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<Candidate> Sort(IEnumerable<Candidate> candidates, CandidateQuery query)
    {
        var ascending = string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);

        IEnumerable<Candidate> By<TKey>(Func<Candidate, TKey> key, IComparer<TKey>? comparer = null) =>
            ascending
                ? candidates.OrderBy(key, comparer).ThenBy(IdNumber)
                : candidates.OrderByDescending(key, comparer).ThenByDescending(IdNumber);

        var text = StringComparer.InvariantCultureIgnoreCase;
        return query.SortBy?.ToLowerInvariant() switch
        {
            "id" => By(IdNumber),
            "firstname" => By(c => c.FirstName, text),
            "lastname" => By(c => c.LastName, text),
            "email" => By(c => c.Email, text),
            "mobilenumber" => By(c => c.MobileNumber, text),
            "currentjobtitle" => By(c => c.CurrentJobTitle, text),
            "currentcompany" => By(c => c.CurrentCompany, text),
            "totalexperience" => By(c => c.TotalExperience),
            "expectedsalary" => By(c => c.ExpectedSalary),
            "noticeperiod" => By(c => CandidateOptions.NoticePeriods.ToList().IndexOf(c.NoticePeriod)),
            "currentlocation" => By(c => c.CurrentLocation, text),
            "status" => By(c => CandidateOptions.Statuses.ToList().IndexOf(c.Status)),
            "sponsorshiprequired" => By(c => c.SponsorshipRequired),
            _ => By(c => c.RegisteredAt),
        };
    }

    private static int IdNumber(Candidate c) => int.Parse(c.Id.AsSpan(c.Id.IndexOf('-') + 1));

    private Candidate ToCandidate(CandidateCreateDto dto, string? resumePath, string? photoPath) => new()
    {
        FirstName = dto.FirstName!,
        LastName = dto.LastName!,
        DateOfBirth = dto.DateOfBirth!.Value,
        Gender = dto.Gender,
        Nationality = dto.Nationality,
        MobileNumber = UaeMobileNumber.Normalize(dto.MobileNumber!)!,
        Email = dto.Email!,
        CurrentLocation = dto.CurrentLocation!,
        Address = dto.Address,
        CurrentJobTitle = dto.CurrentJobTitle!,
        CurrentCompany = dto.CurrentCompany!,
        TotalExperience = dto.TotalExperience!.Value,
        RelevantExperience = dto.RelevantExperience,
        CurrentSalary = dto.CurrentSalary,
        ExpectedSalary = dto.ExpectedSalary,
        NoticePeriod = dto.NoticePeriod!,
        EmploymentStatus = dto.EmploymentStatus!,
        VisaStatus = dto.VisaStatus,
        SponsorshipRequired = dto.SponsorshipRequired,
        PreferredJobLocations = dto.PreferredJobLocations ?? [],
        HighestQualification = dto.HighestQualification,
        TechnicalSkills = dto.TechnicalSkills,
        Certifications = dto.Certifications,
        LinkedInProfile = dto.LinkedInProfile,
        GitHubProfile = dto.GitHubProfile,
        AdditionalComments = dto.AdditionalComments,
        ResumeFileName = CandidateInputSanitizer.SingleLine(Path.GetFileName(dto.Resume?.FileName)),
        ResumePath = resumePath,
        PhotoPath = photoPath,
        RegisteredAt = timeProvider.GetUtcNow(),
    };
}
