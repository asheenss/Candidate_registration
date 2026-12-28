using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

namespace CandidateRegistration.API.Tests;

/// <summary>Nothing here is ever saved, so all of these tests share one server.</summary>
public sealed class ValidationTests(PortalApi api) : IClassFixture<PortalApi>
{
    [Theory]
    [InlineData("firstName")]
    [InlineData("lastName")]
    [InlineData("dateOfBirth")]
    [InlineData("gender")]
    [InlineData("mobileNumber")]
    [InlineData("email")]
    [InlineData("currentLocation")]
    [InlineData("currentJobTitle")]
    [InlineData("currentCompany")]
    [InlineData("totalExperience")]
    [InlineData("noticePeriod")]
    [InlineData("employmentStatus")]
    public async Task Required_field_is_enforced(string field) => await AssertRejectedAsync(field, null);

    [Theory]
    [InlineData("firstName", "   ")]
    [InlineData("firstName", "J0hn")]
    [InlineData("lastName", "<b>Doe</b>")]
    [InlineData("lastName", "-")]
    [InlineData("currentLocation", "1")]
    [InlineData("address", "12345")]
    [InlineData("currentJobTitle", "--")]
    [InlineData("currentCompany", "2026")]
    [InlineData("technicalSkills", "...")]
    [InlineData("certifications", "1 2 3")]
    [InlineData("additionalComments", "???")]
    [InlineData("totalExperience", "8.125")]
    [InlineData("currentSalary", "100.001")]
    [InlineData("email", "not-an-email")]
    [InlineData("email", "john@")]
    [InlineData("email", "john@example")]
    [InlineData("email", "john doe@example.com")]
    [InlineData("email", "a@b@example.com")]
    [InlineData("email", ".john@example.com")]
    [InlineData("email", "jo..hn@example.com")]
    [InlineData("email", "john@-example.com")]
    [InlineData("dateOfBirth", "2999-01-01")]
    [InlineData("dateOfBirth", "1850-01-01")]
    [InlineData("dateOfBirth", "31-12-1990x")]
    [InlineData("mobileNumber", "call me")]
    [InlineData("mobileNumber", "1234567")]
    [InlineData("mobileNumber", "050123456")]
    [InlineData("mobileNumber", "05012345678")]
    [InlineData("mobileNumber", "+9715012345678")]
    [InlineData("mobileNumber", "+9710501234567")]
    [InlineData("mobileNumber", "+97141234567")]
    [InlineData("mobileNumber", "+447946095812")]
    [InlineData("nationality", "Atlantis")]
    [InlineData("gender", "Prefer not to say")]
    [InlineData("totalExperience", "-1")]
    [InlineData("totalExperience", "abc")]
    [InlineData("relevantExperience", "9")] // More than the total of 8.
    [InlineData("expectedSalary", "-5")]
    [InlineData("noticePeriod", "Tomorrow")]
    [InlineData("employmentStatus", "Retired")]
    [InlineData("visaStatus", "Unknown")]
    [InlineData("sponsorshipRequired", "maybe")]
    [InlineData("preferredJobLocations", "Atlantis")]
    [InlineData("linkedInProfile", "javascript:alert(1)//linkedin.com")]
    [InlineData("linkedInProfile", "https://linkedin.com.evil.example/in/john")]
    [InlineData("linkedInProfile", "https://linkedin.com")]
    [InlineData("linkedInProfile", "https://linkedin.com/company/acme")]
    [InlineData("gitHubProfile", "github.com/john")] // The UI adds the missing https://.
    [InlineData("gitHubProfile", "https://github.com")]
    [InlineData("gitHubProfile", "https://github.com/john/project")]
    [InlineData("gitHubProfile", "https://gitlab.com/john")]
    public async Task Invalid_value_is_rejected(string field, string value) => await AssertRejectedAsync(field, value);

    [Fact]
    public async Task Candidate_must_be_at_least_16()
    {
        var tooYoung = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-16).AddDays(2);
        await AssertRejectedAsync("dateOfBirth", tooYoung.ToString("yyyy-MM-dd"));
    }

    [Fact]
    public async Task Overlong_text_is_rejected() => await AssertRejectedAsync("firstName", new string('a', 101));

    [Fact]
    public async Task Every_invalid_field_is_reported_at_once()
    {
        var response = await api.CreateClient().PostAsync(
            "/api/candidates", PortalApi.Form(("firstName", null), ("email", "bad"), ("noticePeriod", null)));

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Email", "FirstName", "NoticePeriod"], problem!.Errors.Keys.Order());
    }

    private async Task AssertRejectedAsync(string field, string? value)
    {
        var response = await api.CreateClient().PostAsync("/api/candidates", PortalApi.Form((field, value)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([field], problem!.Errors.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.False(File.Exists(api.CsvPath));
    }
}
