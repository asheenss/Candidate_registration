namespace CandidateRegistration.API.Models;

/// <summary>A registered candidate, as stored in the CSV file.</summary>
public sealed record Candidate
{
    /// <summary>Assigned by the storage layer when the record is saved.</summary>
    public string Id { get; init; } = string.Empty;

    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required DateOnly DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? Nationality { get; init; }
    public required string MobileNumber { get; init; }
    public required string Email { get; init; }
    public required string CurrentLocation { get; init; }
    public string? Address { get; init; }

    public required string CurrentJobTitle { get; init; }
    public required string CurrentCompany { get; init; }
    public required decimal TotalExperience { get; init; }
    public decimal? RelevantExperience { get; init; }
    public decimal? CurrentSalary { get; init; }
    public decimal? ExpectedSalary { get; init; }
    public required string NoticePeriod { get; init; }
    public required string EmploymentStatus { get; init; }
    public string? VisaStatus { get; init; }

    /// <summary>Whether an employer must sponsor their visa. Null for registrations from before this was asked.</summary>
    public bool? SponsorshipRequired { get; init; }

    public IReadOnlyList<string> PreferredJobLocations { get; init; } = [];

    public string? HighestQualification { get; init; }
    public string? TechnicalSkills { get; init; }
    public string? Certifications { get; init; }
    public string? LinkedInProfile { get; init; }
    public string? GitHubProfile { get; init; }
    public string? AdditionalComments { get; init; }

    /// <summary>The file name the candidate uploaded, for display and download.</summary>
    public string? ResumeFileName { get; init; }

    /// <summary>Path relative to the data directory. Internal: never returned by the API.</summary>
    public string? ResumePath { get; init; }

    /// <summary>Path relative to the data directory. Internal: never returned by the API.</summary>
    public string? PhotoPath { get; init; }

    public required DateTimeOffset RegisteredAt { get; init; }

    /// <summary>The administrator's decision. One of <see cref="CandidateOptions.Statuses"/>.</summary>
    public string Status { get; init; } = CandidateOptions.NewStatus;
}
