using CandidateRegistration.API.Models;

namespace CandidateRegistration.API.DTOs;

/// <summary>Search, sorting and paging options for the candidate list.</summary>
public sealed record CandidateQuery
{
    public const int MaxPageSize = 100;

    /// <summary>Matches name, email, company or job title.</summary>
    public string? Search { get; init; }

    /// <summary>Selected, Shortlisted, New or Rejected. Leave out for all candidates.</summary>
    public string? Status { get; init; }

    /// <summary>
    /// True for candidates who need sponsorship, false for those who do not. Leave out for all, including those who
    /// were never asked.
    /// </summary>
    public bool? SponsorshipRequired { get; init; }

    /// <summary>
    /// One of: id, firstName, lastName, email, mobileNumber, currentJobTitle, currentCompany, totalExperience,
    /// expectedSalary, noticePeriod, currentLocation, registeredAt, status,
    /// sponsorshipRequired. Anything else sorts by registeredAt.
    /// </summary>
    public string? SortBy { get; init; }

    /// <summary>"asc" or "desc" (default).</summary>
    public string? SortDirection { get; init; }

    /// <summary>1-based page number.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Between 1 and 100.</summary>
    public int PageSize { get; init; } = 10;
}

/// <summary>One row of the candidate list.</summary>
public sealed record CandidateListItemDto(
    string Id,
    string FirstName,
    string LastName,
    string Email,
    string MobileNumber,
    string CurrentJobTitle,
    string CurrentCompany,
    decimal TotalExperience,
    decimal? ExpectedSalary,
    string NoticePeriod,
    string CurrentLocation,
    DateTimeOffset RegisteredAt,
    string Status,
    bool? SponsorshipRequired,
    bool HasPhoto)
{
    public static CandidateListItemDto From(Candidate c) => new(
        c.Id, c.FirstName, c.LastName, c.Email, c.MobileNumber, c.CurrentJobTitle, c.CurrentCompany,
        c.TotalExperience, c.ExpectedSalary, c.NoticePeriod, c.CurrentLocation, c.RegisteredAt, c.Status,
        c.SponsorshipRequired, c.PhotoPath is not null);
}

/// <param name="Status">Selected, Shortlisted, New or Rejected.</param>
public sealed record CandidateStatusDto(string? Status);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

public sealed record CandidateStatisticsDto(
    int TotalCandidates, int CurrentlyEmployed, int Unemployed, int AvailableImmediately);
