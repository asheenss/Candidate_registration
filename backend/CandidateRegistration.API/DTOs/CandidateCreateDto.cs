namespace CandidateRegistration.API.DTOs;

/// <summary>
/// Registration form data, sent as multipart/form-data. Required fields are nullable here so that
/// missing values reach CandidateValidator, which reports every problem at once.
/// </summary>
public sealed record CandidateCreateDto
{
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    /// <summary>Format: yyyy-MM-dd.</summary>
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? Nationality { get; init; }
    public string? MobileNumber { get; init; }
    public string? Email { get; init; }
    public string? CurrentLocation { get; init; }
    public string? Address { get; init; }

    public string? CurrentJobTitle { get; init; }
    public string? CurrentCompany { get; init; }
    /// <summary>In years.</summary>
    public decimal? TotalExperience { get; init; }
    /// <summary>In years.</summary>
    public decimal? RelevantExperience { get; init; }
    public decimal? CurrentSalary { get; init; }
    public decimal? ExpectedSalary { get; init; }
    public string? NoticePeriod { get; init; }
    public string? EmploymentStatus { get; init; }
    public string? VisaStatus { get; init; }
    /// <summary>Whether an employer must sponsor their visa.</summary>
    public bool? SponsorshipRequired { get; init; }
    public List<string>? PreferredJobLocations { get; init; }

    public string? HighestQualification { get; init; }
    public string? TechnicalSkills { get; init; }
    public string? Certifications { get; init; }
    public string? LinkedInProfile { get; init; }
    public string? GitHubProfile { get; init; }
    public string? AdditionalComments { get; init; }

    /// <summary>PDF, DOC or DOCX.</summary>
    public IFormFile? Resume { get; init; }

    /// <summary>JPG or PNG.</summary>
    public IFormFile? Photo { get; init; }
}
