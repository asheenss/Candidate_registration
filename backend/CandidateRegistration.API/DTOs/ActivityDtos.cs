namespace CandidateRegistration.API.DTOs;

/// <summary>Filters and paging for the activity log.</summary>
public sealed record ActivityQuery
{
    public const int MaxPageSize = 100;

    /// <summary>Administrator or Visitor. Leave out for both.</summary>
    public string? Actor { get; init; }

    /// <summary>For example "Changed status". Leave out for all actions.</summary>
    public string? Action { get; init; }

    /// <summary>1-based page number.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Between 1 and 100.</summary>
    public int PageSize { get; init; } = 25;
}

/// <summary>One line of the activity log. The candidate name is null when the candidate has been deleted.</summary>
public sealed record ActivityEntryDto(
    DateTimeOffset Time, string Actor, string Action, string? CandidateId, string? CandidateName, string? Details);
