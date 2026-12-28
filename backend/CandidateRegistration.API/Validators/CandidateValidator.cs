using System.Text;
using System.Text.RegularExpressions;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Models;
using Microsoft.Extensions.Options;

namespace CandidateRegistration.API.Validators;

public interface ICandidateValidator
{
    /// <returns>Error messages keyed by field name. Empty when the data is valid.</returns>
    Task<IReadOnlyDictionary<string, string[]>> ValidateAsync(CandidateCreateDto dto, CancellationToken cancellationToken);
}

public sealed class CandidateValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("The registration data is not valid.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

public sealed partial class CandidateValidator(IOptions<StorageOptions> storageOptions, TimeProvider timeProvider)
    : ICandidateValidator
{
    private const int MinimumAge = 16;
    private const int MaximumAge = 100;
    private const int MaximumExperience = 60;
    private const decimal MaximumSalary = 10_000_000;
    private const int MaximumFileNameLength = 150;

    private sealed record FileType(string ContentType, byte[] Signature);

    private static readonly Dictionary<string, FileType> ResumeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = new("application/pdf", "%PDF-"u8.ToArray()),
        [".doc"] = new("application/msword", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]),
        [".docx"] = new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", [0x50, 0x4B, 0x03, 0x04]),
    };

    private static readonly Dictionary<string, FileType> PhotoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new("image/jpeg", [0xFF, 0xD8, 0xFF]),
        [".jpeg"] = new("image/jpeg", [0xFF, 0xD8, 0xFF]),
        [".png"] = new("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
    };

    public async Task<IReadOnlyDictionary<string, string[]>> ValidateAsync(
        CandidateCreateDto dto, CancellationToken cancellationToken)
    {
        var errors = new ErrorList();

        errors.Name(nameof(dto.FirstName), "First name", dto.FirstName);
        errors.Name(nameof(dto.LastName), "Last name", dto.LastName);
        errors.Words(nameof(dto.CurrentLocation), "Current location", dto.CurrentLocation, 100, minimumLetters: 2, required: true);
        errors.Words(nameof(dto.Address), "Address", dto.Address, 500, minimumLetters: 2);
        errors.Words(nameof(dto.CurrentJobTitle), "Current job title", dto.CurrentJobTitle, 150, minimumLetters: 2, required: true);
        errors.Words(nameof(dto.CurrentCompany), "Current company", dto.CurrentCompany, 150, minimumLetters: 1, required: true);
        errors.Words(nameof(dto.TechnicalSkills), "Technical skills", dto.TechnicalSkills, 1000, minimumLetters: 1);
        errors.Words(nameof(dto.Certifications), "Certifications", dto.Certifications, 1000, minimumLetters: 2);
        errors.Words(nameof(dto.AdditionalComments), "Additional comments", dto.AdditionalComments, 2000, minimumLetters: 2);

        ValidateDateOfBirth(dto.DateOfBirth, errors);

        if (errors.Text(nameof(dto.MobileNumber), "Mobile number", dto.MobileNumber, 20, required: true) &&
            UaeMobileNumber.Normalize(dto.MobileNumber!) is null)
        {
            errors.Add(nameof(dto.MobileNumber), "Enter a UAE mobile number, for example +971501234567.");
        }

        if (errors.Text(nameof(dto.Email), "Email address", dto.Email, 254, required: true) &&
            !EmailAddress().IsMatch(dto.Email!))
        {
            errors.Add(nameof(dto.Email), "Enter a valid email address.");
        }

        errors.Number(nameof(dto.TotalExperience), "Total experience", dto.TotalExperience, MaximumExperience, required: true);
        errors.Number(nameof(dto.RelevantExperience), "Relevant experience", dto.RelevantExperience, MaximumExperience);
        errors.Number(nameof(dto.CurrentSalary), "Current salary", dto.CurrentSalary, MaximumSalary);
        errors.Number(nameof(dto.ExpectedSalary), "Expected salary", dto.ExpectedSalary, MaximumSalary);
        if (dto.RelevantExperience > dto.TotalExperience)
        {
            errors.Add(nameof(dto.RelevantExperience), "Relevant experience cannot be more than total experience.");
        }

        errors.Option(nameof(dto.Gender), "gender", dto.Gender, CandidateOptions.Genders, required: true);
        errors.Option(nameof(dto.Nationality), "nationality", dto.Nationality, CandidateOptions.Nationalities);
        errors.Option(nameof(dto.NoticePeriod), "notice period", dto.NoticePeriod, CandidateOptions.NoticePeriods, required: true);
        errors.Option(nameof(dto.EmploymentStatus), "employment status", dto.EmploymentStatus, CandidateOptions.EmploymentStatuses, required: true);
        errors.Option(nameof(dto.VisaStatus), "visa status", dto.VisaStatus, CandidateOptions.VisaStatuses);
        errors.Option(nameof(dto.HighestQualification), "qualification", dto.HighestQualification, CandidateOptions.Qualifications);
        if (dto.PreferredJobLocations?.Any(l => !CandidateOptions.JobLocations.Contains(l)) == true)
        {
            errors.Add(nameof(dto.PreferredJobLocations), "Select preferred job locations from the list.");
        }

        ValidateProfile(nameof(dto.LinkedInProfile), "LinkedIn", dto.LinkedInProfile, "linkedin.com", LinkedInPath(), "https://linkedin.com/in/your-name", errors);
        ValidateProfile(nameof(dto.GitHubProfile), "GitHub", dto.GitHubProfile, "github.com", GitHubPath(), "https://github.com/your-name", errors);

        var limits = storageOptions.Value;
        if (dto.Resume is not null && await GetFileErrorAsync(
            dto.Resume, "resume", ResumeTypes, "PDF, DOC or DOCX", limits.MaxResumeSizeMb, cancellationToken) is { } resumeError)
        {
            errors.Add(nameof(dto.Resume), resumeError);
        }

        if (dto.Photo is not null && await GetFileErrorAsync(
            dto.Photo, "photo", PhotoTypes, "JPG or PNG", limits.MaxPhotoSizeMb, cancellationToken) is { } photoError)
        {
            errors.Add(nameof(dto.Photo), photoError);
        }

        return errors.ToDictionary();
    }

    /// <summary>The content type to send when a stored resume or photo is downloaded.</summary>
    public static string ContentTypeOf(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return ResumeTypes.TryGetValue(extension, out var type) || PhotoTypes.TryGetValue(extension, out type)
            ? type.ContentType
            : "application/octet-stream";
    }

    private void ValidateDateOfBirth(DateOnly? dateOfBirth, ErrorList errors)
    {
        const string field = nameof(CandidateCreateDto.DateOfBirth);
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        if (dateOfBirth is not { } value)
        {
            errors.Add(field, "Date of birth is required.");
        }
        else if (value > today)
        {
            errors.Add(field, "Date of birth cannot be in the future.");
        }
        else if (value > today.AddYears(-MinimumAge))
        {
            errors.Add(field, $"Candidates must be at least {MinimumAge} years old.");
        }
        else if (value < today.AddYears(-MaximumAge))
        {
            errors.Add(field, "Enter a valid date of birth.");
        }
    }

    // Requiring http(s) also keeps "javascript:" links out of the administrator's pages.
    private static void ValidateProfile(
        string field, string label, string? value, string domain, Regex path, string example, ErrorList errors)
    {
        if (!errors.Text(field, $"{label} profile", value, 300) || value is null)
        {
            return;
        }

        var valid = Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
            (uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)) &&
            path.IsMatch(uri.AbsolutePath);
        if (!valid)
        {
            errors.Add(field, $"Enter a {label} profile link, for example {example}.");
        }
    }

    private static async Task<string?> GetFileErrorAsync(
        IFormFile file,
        string label,
        Dictionary<string, FileType> types,
        string typeNames,
        int maximumMb,
        CancellationToken cancellationToken)
    {
        if (!types.TryGetValue(Path.GetExtension(file.FileName), out var type))
        {
            return $"The {label} must be a {typeNames} file.";
        }

        if (file.FileName.Length > MaximumFileNameLength)
        {
            return $"The {label} file name must be {MaximumFileNameLength} characters or fewer.";
        }

        if (file.Length == 0)
        {
            return $"The {label} file is empty.";
        }

        if (file.Length > maximumMb * 1024L * 1024L)
        {
            return $"The {label} must be {maximumMb} MB or smaller.";
        }

        // Browsers send the generic type when the computer has no program registered for the extension.
        if (!type.ContentType.Equals(file.ContentType, StringComparison.OrdinalIgnoreCase) &&
            !"application/octet-stream".Equals(file.ContentType, StringComparison.OrdinalIgnoreCase))
        {
            return $"The {label}'s content type does not match its file extension.";
        }

        var signature = new byte[type.Signature.Length];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(signature, signature.Length, throwOnEndOfStream: false, cancellationToken);
        return read == signature.Length && signature.AsSpan().SequenceEqual(type.Signature)
            ? null
            : $"The {label}'s content does not match its file extension.";
    }

    // These rules, and the ones in ErrorList, are repeated in the UI's contact-validators.ts and text-validators.ts.
    // Change both together.

    /// <summary>Letters of any alphabet, with the marks, joiners and punctuation that names contain.</summary>
    [GeneratedRegex(@"^\p{L}[\p{L}\p{M}\u200C\u200D'’. \-]*\z")]
    private static partial Regex PersonName();

    [GeneratedRegex(@"^(?!\.)(?!.*\.\.)[^\s@,;:<>()\[\]\\""]{1,64}(?<!\.)@(?:[A-Za-z0-9](?:[A-Za-z0-9\-]*[A-Za-z0-9])?\.)+[A-Za-z]{2,}\z", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex EmailAddress();

    [GeneratedRegex(@"^/in/[^/]{3,300}(?:/.*)?\z")]
    private static partial Regex LinkedInPath();

    [GeneratedRegex(@"^/[A-Za-z0-9](?:-?[A-Za-z0-9]){0,38}/?\z")]
    private static partial Regex GitHubPath();

    private sealed class ErrorList
    {
        private readonly Dictionary<string, List<string>> _errors = [];

        public void Add(string field, string message)
        {
            if (!_errors.TryGetValue(field, out var messages))
            {
                _errors[field] = messages = [];
            }

            messages.Add(message);
        }

        public bool Text(string field, string label, string? value, int maximumLength, bool required = false)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                if (required)
                {
                    Add(field, $"{label} is required.");
                }

                return !required;
            }

            if (value.Length > maximumLength)
            {
                Add(field, $"{label} must be {maximumLength} characters or fewer.");
                return false;
            }

            return true;
        }

        public void Name(string field, string label, string? value)
        {
            if (Text(field, label, value, 100, required: true) && !PersonName().IsMatch(value!))
            {
                Add(field, $"{label} can contain only letters, spaces, hyphens, apostrophes and periods.");
            }
        }

        /// <summary>Tells real words from entries such as "12345" or "---".</summary>
        public void Words(
            string field, string label, string? value, int maximumLength, int minimumLetters, bool required = false)
        {
            if (Text(field, label, value, maximumLength, required) &&
                !string.IsNullOrWhiteSpace(value) &&
                value.EnumerateRunes().Count(Rune.IsLetter) < minimumLetters)
            {
                Add(field, $"{label} must include {(minimumLetters == 1 ? "a letter" : $"at least {minimumLetters} letters")}.");
            }
        }

        public void Number(string field, string label, decimal? value, decimal maximum, bool required = false)
        {
            if (value is null)
            {
                if (required)
                {
                    Add(field, $"{label} is required.");
                }
            }
            else if (value < 0 || value > maximum)
            {
                Add(field, FormattableString.Invariant($"{label} must be between 0 and {maximum:0}."));
            }
            else if (decimal.Round(value.Value, 2) != value)
            {
                Add(field, $"{label} can have no more than 2 decimal places.");
            }
        }

        public void Option(string field, string label, string? value, IReadOnlyList<string> options, bool required = false)
        {
            if (value is null ? required : !options.Contains(value))
            {
                Add(field, $"Select the {label} from the list.");
            }
        }

        public IReadOnlyDictionary<string, string[]> ToDictionary() =>
            _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
    }
}
