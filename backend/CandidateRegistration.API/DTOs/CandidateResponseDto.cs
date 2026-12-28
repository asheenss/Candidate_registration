using CandidateRegistration.API.Models;

namespace CandidateRegistration.API.DTOs;

/// <summary>Complete candidate details.</summary>
public sealed record CandidateResponseDto
{
    public required string Id { get; init; }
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
    /// <summary>Null when it was not asked or not answered.</summary>
    public bool? SponsorshipRequired { get; init; }
    public required IReadOnlyList<string> PreferredJobLocations { get; init; }
    public string? HighestQualification { get; init; }
    public string? TechnicalSkills { get; init; }
    public string? Certifications { get; init; }
    public string? LinkedInProfile { get; init; }
    public string? GitHubProfile { get; init; }
    public string? AdditionalComments { get; init; }

    /// <summary>Original file name, or null when no resume was uploaded.</summary>
    public string? ResumeFileName { get; init; }
    public required bool HasPhoto { get; init; }
    public required DateTimeOffset RegisteredAt { get; init; }

    /// <summary>Selected, Shortlisted, New or Rejected.</summary>
    public required string Status { get; init; }

    public static CandidateResponseDto From(Candidate c) => new()
    {
        Id = c.Id,
        FirstName = c.FirstName,
        LastName = c.LastName,
        DateOfBirth = c.DateOfBirth,
        Gender = c.Gender,
        Nationality = c.Nationality,
        MobileNumber = c.MobileNumber,
        Email = c.Email,
        CurrentLocation = c.CurrentLocation,
        Address = c.Address,
        CurrentJobTitle = c.CurrentJobTitle,
        CurrentCompany = c.CurrentCompany,
        TotalExperience = c.TotalExperience,
        RelevantExperience = c.RelevantExperience,
        CurrentSalary = c.CurrentSalary,
        ExpectedSalary = c.ExpectedSalary,
        NoticePeriod = c.NoticePeriod,
        EmploymentStatus = c.EmploymentStatus,
        VisaStatus = c.VisaStatus,
        SponsorshipRequired = c.SponsorshipRequired,
        PreferredJobLocations = c.PreferredJobLocations,
        HighestQualification = c.HighestQualification,
        TechnicalSkills = c.TechnicalSkills,
        Certifications = c.Certifications,
        LinkedInProfile = c.LinkedInProfile,
        GitHubProfile = c.GitHubProfile,
        AdditionalComments = c.AdditionalComments,
        ResumeFileName = c.ResumeFileName,
        HasPhoto = c.PhotoPath is not null,
        RegisteredAt = c.RegisteredAt,
        Status = c.Status,
    };
}
