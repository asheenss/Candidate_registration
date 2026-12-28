using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Tests;

public sealed class RegistrationTests : IDisposable
{
    private readonly PortalApi _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Valid_registration_returns_the_saved_candidate_with_an_id_and_timestamp()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var response = await _api.CreateClient().PostAsync("/api/candidates", PortalApi.Form());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await response.Content.ReadFromJsonAsync<CandidateResponseDto>();
        Assert.Equal("CAND-0001", saved!.Id);
        Assert.Equal("John", saved.FirstName);
        Assert.Equal(new DateOnly(1990, 5, 10), saved.DateOfBirth);
        Assert.InRange(saved.RegisteredAt, before, DateTimeOffset.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task Optional_fields_are_saved()
    {
        var form = PortalApi.Form(
            ("gender", "Female"), ("visaStatus", "Golden Visa"), ("relevantExperience", "5.5"),
            ("expectedSalary", "25000.50"), ("linkedInProfile", "https://www.linkedin.com/in/john"),
            ("gitHubProfile", "https://github.com/john"), ("highestQualification", "Master's Degree"));
        form.Add(new StringContent("Dubai"), "preferredJobLocations");
        form.Add(new StringContent("Remote"), "preferredJobLocations");
        (await _api.CreateClient().PostAsync("/api/candidates", form)).EnsureSuccessStatusCode();

        var saved = await (await _api.CreateAdminClientAsync())
            .GetFromJsonAsync<CandidateResponseDto>("/api/candidates/CAND-0001");

        Assert.Equal("Female", saved!.Gender);
        Assert.Equal("Golden Visa", saved.VisaStatus);
        Assert.Equal(5.5m, saved.RelevantExperience);
        Assert.Equal(25000.50m, saved.ExpectedSalary);
        Assert.Equal(["Dubai", "Remote"], saved.PreferredJobLocations);
        Assert.Equal("Master's Degree", saved.HighestQualification);
    }

    [Fact]
    public async Task List_can_be_filtered_and_sorted_by_sponsorship()
    {
        foreach (var (name, sponsorship) in new[] { ("Sara", "true"), ("John", "false"), ("Adam", null), ("Omar", "true") })
        {
            var form = PortalApi.Form(
                ("firstName", name), ("email", $"{name}@s.example"), ("sponsorshipRequired", sponsorship));
            (await _api.CreateClient().PostAsync("/api/candidates", form)).EnsureSuccessStatusCode();
        }

        var admin = await _api.CreateAdminClientAsync();
        await admin.PutAsJsonAsync("/api/candidates/CAND-0004/status", new CandidateStatusDto("Shortlisted"));
        async Task<string> NamesAsync(string query) => string.Join(',',
            (await admin.GetFromJsonAsync<PagedResult<CandidateListItemDto>>(
                $"/api/candidates?sortBy=sponsorshipRequired&sortDirection=asc&{query}"))!.Items.Select(c => c.FirstName));

        Assert.Equal("Adam,John,Sara,Omar", await NamesAsync(""));
        Assert.Equal("Adam,John,Sara,Omar", await NamesAsync("sponsorshipRequired=")); // As the UI sends "All".
        Assert.Equal("Sara,Omar", await NamesAsync("sponsorshipRequired=true"));
        Assert.Equal("John", await NamesAsync("sponsorshipRequired=false"));
        Assert.Equal("Omar", await NamesAsync("sponsorshipRequired=true&status=Shortlisted"));
    }

    [Theory]
    [InlineData("true", true, ",Yes")]
    [InlineData("false", false, ",No")]
    [InlineData(null, null, ",")]
    public async Task Sponsorship_is_saved_shown_and_exported(string? sent, bool? expected, string exported)
    {
        var form = PortalApi.Form(("sponsorshipRequired", sent));
        (await _api.CreateClient().PostAsync("/api/candidates", form)).EnsureSuccessStatusCode();
        var admin = await _api.CreateAdminClientAsync();

        var saved = await admin.GetFromJsonAsync<CandidateResponseDto>("/api/candidates/CAND-0001");
        Assert.Equal(expected, saved!.SponsorshipRequired);
        var lines = (await admin.GetStringAsync("/api/candidates/export")).TrimEnd().Split("\r\n");
        Assert.EndsWith(",SponsorshipRequired", lines[0]);
        Assert.EndsWith($",New{exported}", lines[1]);
    }

    [Theory]
    [InlineData("nationality", "United Arab Emirates")]
    [InlineData("firstName", "José María")]
    [InlineData("lastName", "O'Brien-Smith")]
    [InlineData("lastName", "علي")]
    [InlineData("lastName", "李")]
    [InlineData("currentLocation", "دبي")]
    [InlineData("currentCompany", "3M")]
    [InlineData("technicalSkills", "C")]
    [InlineData("address", "Villa 12\nAl Wasl Road")]
    [InlineData("currentSalary", "0")]
    [InlineData("email", "first.last+tag@mail.example.co")]
    [InlineData("linkedInProfile", "https://ae.linkedin.com/in/john-doe-123/?locale=ar")]
    [InlineData("linkedInProfile", "https://linkedin.com/in/محمد-علي")]
    [InlineData("gitHubProfile", "https://github.com/john-doe?tab=stars")]
    public async Task Valid_detail_is_accepted(string field, string value)
    {
        var response = await _api.CreateClient().PostAsync("/api/candidates", PortalApi.Form((field, value)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("501234567")]
    [InlineData("050 123 4567")]
    [InlineData("971501234567")]
    [InlineData("+971 (50) 123-4567")]
    [InlineData("00971501234567")]
    public async Task Mobile_number_is_saved_with_the_country_code(string value)
    {
        var response = await _api.CreateClient().PostAsync("/api/candidates", PortalApi.Form(("mobileNumber", value)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var candidate = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("+971501234567", candidate.RootElement.GetProperty("mobileNumber").GetString());
    }

    [Theory]
    [InlineData(" JOHN@example.com ", "0509999999", "Email")]
    [InlineData("other@example.com", "050 123 4567", "MobileNumber")]
    [InlineData("john@example.com", "00971501234567", "Email,MobileNumber")]
    public async Task Same_email_or_mobile_number_cannot_register_twice(string email, string mobileNumber, string fields)
    {
        var client = _api.CreateClient();
        await client.PostAsync(
            "/api/candidates", PortalApi.Form(("email", "john@example.com"), ("mobileNumber", "+971501234567")));

        var second = await client.PostAsync(
            "/api/candidates", PortalApi.Form(("email", email), ("mobileNumber", mobileNumber)));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var json = await second.Content.ReadAsStringAsync();
        Assert.DoesNotContain("CAND-", json);
        using var problem = JsonDocument.Parse(json);
        Assert.Equal(
            fields.Split(','), problem.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());
    }

    [Theory]
    [InlineData("john@example.com", null)]
    [InlineData(null, "0501234567")]
    public async Task Simultaneous_duplicates_are_saved_once(string? email, string? mobileNumber)
    {
        var client = _api.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => client.PostAsync(
            "/api/candidates",
            PortalApi.Form(
                ("email", email ?? $"user{i}@example.com"),
                ("mobileNumber", mobileNumber ?? PortalApi.NextMobileNumber())))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Concurrent_registrations_all_get_saved_with_unique_ids()
    {
        const int count = 50;
        var client = _api.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, count).Select(i => client.PostAsync(
            "/api/candidates", PortalApi.Form(("email", $"user{i}@example.com"), ("address", "Line 1\nLine \"2\", end")))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var saved = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<CandidateResponseDto>()));
        Assert.Equal(count, saved.Select(c => c!.Id).Distinct().Count());

        var list = await (await _api.CreateAdminClientAsync())
            .GetFromJsonAsync<PagedResult<CandidateListItemDto>>("/api/candidates?pageSize=100");
        Assert.Equal(count, list!.TotalCount);
        Assert.Equal(count, list.Items.Select(c => c.Email).Distinct().Count());
    }

    [Fact]
    public async Task Registrations_are_rate_limited()
    {
        _api.Settings["RateLimiting:RegistrationsPerMinute"] = "2";
        var client = _api.CreateClient();
        for (var i = 0; i < 2; i++)
        {
            var allowed = await client.PostAsync("/api/candidates", PortalApi.Form(("email", $"user{i}@example.com")));
            Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        }

        var blocked = await client.PostAsync("/api/candidates", PortalApi.Form(("email", "user3@example.com")));

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.Contains("Retry-After"));
        Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Response_never_includes_the_storage_path()
    {
        var response = await _api.CreateClient().PostAsync(
            "/api/candidates", PortalApi.FormWithResume("cv.pdf", "application/pdf", PortalApi.Pdf()));

        var json = await response.Content.ReadAsStringAsync();
        Assert.Equal("cv.pdf", JsonDocument.Parse(json).RootElement.GetProperty("resumeFileName").GetString());
        Assert.DoesNotContain("resumePath", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("resumes/", json);
    }
}
