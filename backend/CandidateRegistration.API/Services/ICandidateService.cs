using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Services;

public interface ICandidateService
{
    /// <exception cref="Validators.CandidateValidationException">The data is not valid.</exception>
    /// <exception cref="Data.DuplicateCandidateException">The email address or mobile number is already registered.</exception>
    Task<CandidateResponseDto> RegisterAsync(CandidateCreateDto dto, CancellationToken cancellationToken);

    Task<PagedResult<CandidateListItemDto>> SearchAsync(CandidateQuery query, CancellationToken cancellationToken);

    /// <returns>Null when there is no such candidate.</returns>
    Task<CandidateResponseDto?> GetByIdAsync(string id, CancellationToken cancellationToken);

    /// <returns>The updated candidate, or null when there is no such candidate.</returns>
    /// <exception cref="Validators.CandidateValidationException">The status is not one of the allowed values.</exception>
    Task<CandidateResponseDto?> SetStatusAsync(string id, string? status, CancellationToken cancellationToken);

    /// <summary>Permanently deletes a candidate's details, resume and photo.</summary>
    /// <returns>False when there is no such candidate.</returns>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken);

    /// <returns>Null when there is no such candidate, or the candidate has no resume.</returns>
    Task<CandidateFile?> GetResumeAsync(string id, CancellationToken cancellationToken);

    /// <returns>Null when there is no such candidate, or the candidate has no photo.</returns>
    Task<CandidateFile?> GetPhotoAsync(string id, CancellationToken cancellationToken);

    /// <summary>Notes that a candidate's ID card was downloaded. The browser makes the card itself.</summary>
    /// <returns>False when there is no such candidate.</returns>
    Task<bool> RecordIdCardDownloadAsync(string id, CancellationToken cancellationToken);

    /// <summary>All candidates as a UTF-8 CSV file that is safe to open in a spreadsheet.</summary>
    Task<byte[]> ExportAsync(CancellationToken cancellationToken);

    Task<CandidateStatisticsDto> GetStatisticsAsync(CancellationToken cancellationToken);
}

public sealed record CandidateFile(Stream Content, string ContentType, string FileName);
