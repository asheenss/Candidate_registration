using CandidateRegistration.API.Data;
using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Models;

namespace CandidateRegistration.API.Services;

public interface IActivityService
{
    /// <summary>
    /// Adds a line to the activity log. A failure is reported in the server's own log only: the action itself has
    /// already happened.
    /// </summary>
    /// <param name="action">One of <see cref="ActivityActions"/>.</param>
    /// <param name="candidateId">The candidate concerned, if any.</param>
    /// <param name="details">Must not contain personal details, because the log outlives deleted candidates.</param>
    /// <param name="actor">Leave out for whoever sent the current request.</param>
    Task RecordAsync(string action, string? candidateId = null, string? details = null, string? actor = null);

    /// <summary>The matching entries, newest first.</summary>
    Task<PagedResult<ActivityEntryDto>> SearchAsync(ActivityQuery query, CancellationToken cancellationToken);
}

public sealed class ActivityService(
    IActivityStore store,
    ICandidateStore candidateStore,
    IHttpContextAccessor httpContextAccessor,
    TimeProvider timeProvider,
    ILogger<ActivityService> logger) : IActivityService
{
    public async Task RecordAsync(string action, string? candidateId, string? details, string? actor)
    {
        actor ??= httpContextAccessor.HttpContext?.User.IsInRole(AuthService.AdminRole) == true
            ? ActivityActors.Administrator
            : ActivityActors.Visitor;

        try
        {
            await store.AddAsync(new ActivityEntry(timeProvider.GetUtcNow(), actor, action, candidateId, details));
        }
        catch (StorageUnavailableException ex)
        {
            logger.LogError(ex, "Missing from the activity log: {Actor}, {Action}, {CandidateId}, {Details}",
                actor, action, candidateId, details);
        }
    }

    public async Task<PagedResult<ActivityEntryDto>> SearchAsync(
        ActivityQuery query, CancellationToken cancellationToken)
    {
        IEnumerable<ActivityEntry> entries = await store.GetAllAsync(cancellationToken);

        if (query.Actor?.Trim() is { Length: > 0 } actor)
        {
            entries = entries.Where(e => e.Actor.Equals(actor, StringComparison.OrdinalIgnoreCase));
        }

        if (query.Action?.Trim() is { Length: > 0 } action)
        {
            entries = entries.Where(e => e.Action.Equals(action, StringComparison.OrdinalIgnoreCase));
        }

        var matches = entries.Reverse().ToList();
        var pageSize = Math.Clamp(query.PageSize, 1, ActivityQuery.MaxPageSize);
        var page = Math.Max(query.Page, 1);

        var names = (await candidateStore.GetAllAsync(cancellationToken))
            .DistinctBy(c => c.Id)
            .ToDictionary(c => c.Id, c => $"{c.FirstName} {c.LastName}");
        var items = matches
            .Skip((int)Math.Min((page - 1L) * pageSize, int.MaxValue))
            .Take(pageSize)
            .Select(e => new ActivityEntryDto(
                e.Time, e.Actor, e.Action, e.CandidateId, names.GetValueOrDefault(e.CandidateId ?? string.Empty), e.Details))
            .ToList();

        return new PagedResult<ActivityEntryDto>(items, matches.Count, page, pageSize);
    }
}
