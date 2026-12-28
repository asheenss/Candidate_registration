using System.Net;
using System.Net.Http.Json;
using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Tests;

public sealed class ActivityTests : IDisposable
{
    private readonly PortalApi _api = new();

    private string LogPath => Path.Combine(_api.DataDirectory, "activity.csv");

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Administrator_actions_are_logged_newest_first()
    {
        var admin = await _api.CreateAdminClientAsync();
        await _api.CreateClient().PostAsync(
            "/api/candidates", PortalApi.FormWithResume("cv.pdf", "application/pdf", PortalApi.Pdf()));

        await admin.GetAsync("/api/candidates/cand-0001");
        await admin.PutAsJsonAsync("/api/candidates/CAND-0001/status", new CandidateStatusDto("Shortlisted"));
        await admin.PutAsJsonAsync("/api/candidates/CAND-0001/status", new CandidateStatusDto("Shortlisted")); // No change.
        await admin.GetAsync("/api/candidates/CAND-0001/resume");
        await admin.PostAsync("/api/candidates/CAND-0001/id-card-downloads", null);
        await admin.GetAsync("/api/candidates/export");
        await admin.PostAsync("/api/auth/logout", null);

        var log = await GetAsync(admin);
        Assert.Equal(
            [
                "Administrator|Signed out||",
                "Administrator|Exported candidates||1 candidate",
                "Administrator|Downloaded ID card|John Doe|",
                "Administrator|Downloaded resume|John Doe|",
                "Administrator|Changed status|John Doe|New to Shortlisted",
                "Administrator|Viewed details|John Doe|",
                "Visitor|Registered|John Doe|",
                "Administrator|Signed in||",
            ],
            log.Items.Select(Describe));
        Assert.Equal(8, log.TotalCount);
        Assert.Equal("CAND-0001", log.Items[5].CandidateId);
        Assert.InRange(log.Items[0].Time, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Refused_registrations_and_sign_ins_are_logged_without_what_was_typed()
    {
        var visitor = _api.CreateClient();
        await visitor.PostAsync("/api/candidates", PortalApi.Form(("mobileNumber", "+971501234567")));
        await visitor.PostAsync("/api/candidates", PortalApi.Form());
        await visitor.PostAsync("/api/candidates", PortalApi.Form(("mobileNumber", "+971501234567")));
        await visitor.PostAsync("/api/candidates", PortalApi.Form(("mobileNumber", "0501234567"), ("email", "a@b.example")));
        await visitor.PostAsync("/api/candidates", PortalApi.Form(("firstName", "J0hn"), ("currentCompany", "2026")));
        await visitor.PostAsJsonAsync("/api/auth/login", new LoginRequestDto("my-secret", "wrong password"));

        var log = await GetAsync(await _api.CreateAdminClientAsync(), "actor=visitor");
        Assert.Equal(
            [
                "Visitor|Sign-in failed||",
                "Visitor|Registration refused||Not valid: First Name, Current Company",
                "Visitor|Registration refused||Mobile number already registered",
                "Visitor|Registration refused||Email address and mobile number already registered",
                "Visitor|Registration refused||Email address already registered",
                "Visitor|Registered|John Doe|",
            ],
            log.Items.Select(Describe));

        var text = await File.ReadAllTextAsync(LogPath);
        Assert.All(
            ["John", "J0hn", "john@example.com", "501234567", "my-secret", "wrong password"],
            typed => Assert.DoesNotContain(typed, text));
    }

    [Fact]
    public async Task Deleted_candidate_stays_in_the_log_by_id_only()
    {
        var admin = await _api.CreateAdminClientAsync();
        await admin.PostAsync("/api/candidates", PortalApi.Form());
        await admin.DeleteAsync("/api/candidates/CAND-0001");

        var log = await GetAsync(admin);

        Assert.Equal(["Deleted candidate", "Registered", "Signed in"], log.Items.Select(e => e.Action));
        Assert.All(log.Items.Take(2), entry =>
        {
            Assert.Equal("CAND-0001", entry.CandidateId);
            Assert.Null(entry.CandidateName);
        });
    }

    [Fact]
    public async Task Requests_about_a_missing_candidate_are_not_logged()
    {
        var admin = await _api.CreateAdminClientAsync();

        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PostAsync("/api/candidates/CAND-0009/id-card-downloads", null)).StatusCode);
        await admin.GetAsync("/api/candidates/CAND-0009");
        await admin.DeleteAsync("/api/candidates/CAND-0009");

        Assert.Equal(1, (await GetAsync(admin)).TotalCount); // The sign-in.
    }

    [Fact]
    public async Task Log_can_be_filtered_and_paged()
    {
        var admin = await _api.CreateAdminClientAsync();
        for (var i = 1; i <= 5; i++)
        {
            await admin.PostAsync("/api/candidates", PortalApi.Form(("email", $"p{i}@log.example")));
            await admin.GetAsync($"/api/candidates/CAND-000{i}");
        }

        var page = await GetAsync(admin, "action=viewed%20details&actor=Administrator&page=2&pageSize=2");

        Assert.Equal(5, page.TotalCount);
        Assert.Equal(["CAND-0003", "CAND-0002"], page.Items.Select(e => e.CandidateId));
        Assert.Empty((await GetAsync(admin, "action=Unknown")).Items);
        Assert.Single((await GetAsync(admin, "page=-1&pageSize=0")).Items);
    }

    [Fact]
    public async Task Actions_still_work_when_the_log_cannot_be_written()
    {
        var admin = await _api.CreateAdminClientAsync();
        await using (new FileStream(LogPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(HttpStatusCode.Created,
                (await admin.PostAsync("/api/candidates", PortalApi.Form())).StatusCode);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.GetAsync("/api/activity")).StatusCode);
        }

        Assert.Equal(1, (await GetAsync(admin)).TotalCount);
    }

    [Fact]
    public async Task Damaged_line_does_not_hide_the_others()
    {
        var admin = await _api.CreateAdminClientAsync();
        await File.AppendAllTextAsync(LogPath, "\"broken,line\r\nyesterday,Administrator,Signed in,,\r\nno line break");
        await admin.PostAsync("/api/auth/logout", null);

        Assert.Equal(["Signed out", "Signed in"], (await GetAsync(admin)).Items.Select(e => e.Action));
    }

    [Fact]
    public async Task Simultaneous_actions_are_all_logged()
    {
        var admin = await _api.CreateAdminClientAsync();

        await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => admin.GetAsync("/api/candidates/export")));

        Assert.Equal(50, (await GetAsync(admin, "action=Exported candidates")).TotalCount);
    }

    private static async Task<PagedResult<ActivityEntryDto>> GetAsync(HttpClient admin, string query = "") =>
        (await admin.GetFromJsonAsync<PagedResult<ActivityEntryDto>>($"/api/activity?{query}"))!;

    private static string Describe(ActivityEntryDto e) => $"{e.Actor}|{e.Action}|{e.CandidateName}|{e.Details}";
}
