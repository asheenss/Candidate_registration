using System.Net;
using System.Net.Http.Json;
using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Tests;

public sealed class ReviewTests : IAsyncLifetime
{
    private readonly PortalApi _api = new();
    private HttpClient _admin = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await _api.CreateAdminClientAsync();
        foreach (var name in new[] { "Sara", "John", "Adam" })
        {
            await RegisterAsync(name);
        }
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Status_starts_as_new_and_can_be_changed_and_changed_back()
    {
        Assert.Equal("New", (await GetAsync("CAND-0002")).Status);

        foreach (var status in new[] { "Shortlisted", "Selected", "Rejected", "New" })
        {
            var response = await SetStatusAsync("CAND-0002", status);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(status, (await response.Content.ReadFromJsonAsync<CandidateResponseDto>())!.Status);
            Assert.Equal(status, (await GetAsync("CAND-0002")).Status);
        }

        Assert.Equal("New", (await GetAsync("CAND-0001")).Status);
    }

    [Fact]
    public async Task List_can_be_filtered_and_sorted_by_status_and_export_includes_it()
    {
        await SetStatusAsync("CAND-0001", "Rejected");
        await SetStatusAsync("CAND-0003", "Shortlisted");

        Assert.Equal("Adam", await NamesAsync("status=shortlisted"));
        Assert.Equal("John", await NamesAsync("status=New"));
        Assert.Equal("Adam,John,Sara", await NamesAsync("sortBy=status&sortDirection=asc"));
        await SetStatusAsync("CAND-0001", "Selected");
        Assert.Equal("Sara,Adam,John", await NamesAsync("sortBy=status&sortDirection=asc"));
        Assert.Contains(",Shortlisted,", await _admin.GetStringAsync("/api/candidates/export"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hired")]
    [InlineData("Deleted")]
    public async Task Unknown_status_is_rejected(string? status)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusAsync("CAND-0001", status)).StatusCode);
        Assert.Equal("New", (await GetAsync("CAND-0001")).Status);
    }

    [Fact]
    public async Task Deleting_removes_the_details_and_the_resume_everywhere()
    {
        var form = PortalApi.FormWithResume("cv.pdf", "application/pdf", PortalApi.Pdf());
        (await _admin.PostAsync("/api/candidates", form)).EnsureSuccessStatusCode();
        Assert.Single(Directory.GetFiles(_api.ResumeDirectory));

        var response = await _admin.DeleteAsync("/api/candidates/CAND-0004");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync("/api/candidates/CAND-0004")).StatusCode);
        Assert.Equal("Adam,John,Sara", await NamesAsync(""));
        Assert.Equal(3, (await _admin.GetFromJsonAsync<CandidateStatisticsDto>("/api/candidates/statistics"))!.TotalCandidates);
        Assert.DoesNotContain("CAND-0004", await _admin.GetStringAsync("/api/candidates/export"));
        Assert.DoesNotContain("john@example.com", await File.ReadAllTextAsync(_api.CsvPath));
        Assert.Empty(Directory.GetFiles(_api.ResumeDirectory));
    }

    [Fact]
    public async Task Deleted_candidate_can_register_again_with_a_new_id()
    {
        await _admin.DeleteAsync("/api/candidates/CAND-0003");

        Assert.Equal("CAND-0004", (await RegisterAsync("Adam")).Id);
    }

    [Fact]
    public async Task Missing_candidate_returns_not_found()
    {
        await _admin.DeleteAsync("/api/candidates/CAND-0001");

        foreach (var id in new[] { "CAND-0001", "CAND-9999" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await SetStatusAsync(id, "Rejected")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync($"/api/candidates/{id}")).StatusCode);
        }
    }

    private async Task<CandidateResponseDto> RegisterAsync(string name)
    {
        var form = PortalApi.Form(("firstName", name), ("email", $"{name}@review.example"));
        var response = await _admin.PostAsync("/api/candidates", form);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CandidateResponseDto>())!;
    }

    private Task<HttpResponseMessage> SetStatusAsync(string id, string? status) =>
        _admin.PutAsJsonAsync($"/api/candidates/{id}/status", new CandidateStatusDto(status));

    private async Task<CandidateResponseDto> GetAsync(string id) =>
        (await _admin.GetFromJsonAsync<CandidateResponseDto>($"/api/candidates/{id}"))!;

    private async Task<string> NamesAsync(string query) => string.Join(',',
        (await _admin.GetFromJsonAsync<PagedResult<CandidateListItemDto>>($"/api/candidates?{query}"))!
            .Items.Select(c => c.FirstName));
}
