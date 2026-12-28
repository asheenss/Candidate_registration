namespace CandidateRegistration.API.Models;

/// <summary>
/// One line of the activity log. It names a candidate by ID only, so that deleting a candidate leaves no personal
/// details behind.
/// </summary>
public sealed record ActivityEntry(
    DateTimeOffset Time, string Actor, string Action, string? CandidateId, string? Details);

public static class ActivityActors
{
    public const string Administrator = "Administrator";

    /// <summary>Anyone who is not signed in.</summary>
    public const string Visitor = "Visitor";
}

/// <summary>The UI offers the same list as a filter, in activity.service.ts. Change both together.</summary>
public static class ActivityActions
{
    public const string SignedIn = "Signed in";
    public const string SignInFailed = "Sign-in failed";
    public const string SignedOut = "Signed out";
    public const string ViewedDetails = "Viewed details";
    public const string ChangedStatus = "Changed status";
    public const string DownloadedResume = "Downloaded resume";
    public const string DownloadedIdCard = "Downloaded ID card";
    public const string ExportedCandidates = "Exported candidates";
    public const string DeletedCandidate = "Deleted candidate";
    public const string Registered = "Registered";
    public const string RegistrationRefused = "Registration refused";
}
