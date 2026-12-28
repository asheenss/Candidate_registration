using CandidateRegistration.API.Models;

namespace CandidateRegistration.API.Data;

/// <summary>Persistent storage for candidate records.</summary>
public interface ICandidateStore
{
    Task<IReadOnlyList<Candidate>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Assigns a unique ID and saves the candidate.</summary>
    /// <exception cref="DuplicateCandidateException">The email address or mobile number is already registered.</exception>
    /// <exception cref="StorageUnavailableException">The file could not be written.</exception>
    Task<Candidate> AddAsync(Candidate candidate, CancellationToken cancellationToken);

    /// <returns>The candidate as it was before, or null when there is no such candidate.</returns>
    /// <exception cref="StorageUnavailableException">The file could not be written.</exception>
    Task<Candidate?> SetStatusAsync(string id, string status, CancellationToken cancellationToken);

    /// <summary>Permanently removes a candidate's details. The ID is not used again.</summary>
    /// <returns>The removed candidate, or null when there is no such candidate.</returns>
    /// <exception cref="StorageUnavailableException">The file could not be written.</exception>
    Task<Candidate?> DeleteAsync(string id, CancellationToken cancellationToken);
}

public sealed class DuplicateCandidateException(bool sameEmail, bool sameMobileNumber)
    : Exception("The email address or mobile number is already registered.")
{
    public bool SameEmail { get; } = sameEmail;

    public bool SameMobileNumber { get; } = sameMobileNumber;
}

public sealed class StorageUnavailableException(string message, Exception innerException)
    : Exception(message, innerException);
