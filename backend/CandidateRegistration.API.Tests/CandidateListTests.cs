using System.Net;
using System.Net.Http.Json;
using System.Text;
using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Tests;

public sealed class CandidateListTests : IAsyncLifetime
{
    private readonly PortalApi _api = new();
    private HttpClient _admin = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await _api.CreateAdminClientAsync();
        await AddAsync(("firstName", "Sara"), ("lastName", "Ahmed"), ("email", "sara@example.com"),
            ("currentCompany", "Falcon Bank"), ("currentJobTitle", "Analyst"), ("totalExperience", "10"),
            ("noticePeriod", "Immediate"), ("employmentStatus", "Unemployed"));
        await AddAsync(("firstName", "John"), ("lastName", "Doe"), ("email", "john@example.com"),
            ("totalExperience", "2.5"), ("noticePeriod", "More than 90 Days"));
        await AddAsync(("firstName", "adam"), ("lastName", "Smith"), ("email", "adam@corp.example"),
            ("totalExperience", "9"), ("noticePeriod", "15 Days"), ("employmentStatus", "Freelance"));
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Theory]
    [InlineData("", "adam,John,Sara")] // Newest first.
    [InlineData("search=SARA", "Sara")]
    [InlineData("search=john doe", "John")]
    [InlineData("search=corp.example", "adam")]
    [InlineData("search=falcon", "Sara")]
    [InlineData("search=analyst", "Sara")]
    [InlineData("search=nobody", "")]
    [InlineData("sortBy=firstName&sortDirection=asc", "adam,John,Sara")]
    [InlineData("sortBy=totalExperience&sortDirection=desc", "Sara,adam,John")]
    [InlineData("sortBy=noticePeriod&sortDirection=asc", "Sara,adam,John")]
    [InlineData("sortBy=id&sortDirection=asc&page=2&pageSize=2", "adam")]
    [InlineData("page=99", "")]
    [InlineData("page=2147483647&pageSize=100", "")]
    public async Task Search_sort_and_paging(string query, string expectedNames)
    {
        var result = await ListAsync(query);

        Assert.Equal(expectedNames, string.Join(',', result.Items.Select(c => c.FirstName)));
    }

    [Fact]
    public async Task Total_count_covers_all_matches_and_page_size_is_capped()
    {
        Assert.Equal(3, (await ListAsync("pageSize=1")).TotalCount);
        Assert.Equal(CandidateQuery.MaxPageSize, (await ListAsync("pageSize=5000")).PageSize);
        Assert.Equal(1, (await ListAsync("page=-3&pageSize=0")).Page);
    }

    [Fact]
    public async Task Candidate_can_be_retrieved_by_id()
    {
        var candidate = await _admin.GetFromJsonAsync<CandidateResponseDto>("/api/candidates/CAND-0002");

        Assert.Equal("john@example.com", candidate!.Email);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync("/api/candidates/CAND-9999")).StatusCode);
    }

    [Fact]
    public async Task Statistics_are_counted()
    {
        var statistics = await _admin.GetFromJsonAsync<CandidateStatisticsDto>("/api/candidates/statistics");

        Assert.Equal(new CandidateStatisticsDto(3, 1, 1, 1), statistics);
    }

    [Fact]
    public async Task Export_is_safe_for_spreadsheets_and_leaves_out_internal_paths()
    {
        await AddAsync(("currentCompany", "=HYPERLINK(\"http://evil.example\")"), ("lastName", "علي"),
            ("email", "x@example.com"), ("mobileNumber", "+971501234567"), ("additionalComments", "@SUM(A1), \"hi\"\nbye"));

        var response = await _admin.GetAsync("/api/candidates/export");

        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("candidates-", response.Content.Headers.ContentDisposition!.FileName);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        var csv = Encoding.UTF8.GetString(bytes);
        Assert.Contains("CAND-0004,John,علي,", csv);
        Assert.Contains(",\"'=HYPERLINK(\"\"http://evil.example\"\")\",", csv);
        Assert.Contains(",'+971501234567,", csv);
        Assert.Contains(",\"'@SUM(A1), \"\"hi\"\"\nbye\",", csv);
        Assert.Contains("CAND-0001", csv);
        Assert.DoesNotContain("ResumePath", csv);
    }

    private async Task AddAsync(params (string, string?)[] fields) =>
        (await _admin.PostAsync("/api/candidates", PortalApi.Form(fields))).EnsureSuccessStatusCode();

    private async Task<PagedResult<CandidateListItemDto>> ListAsync(string query) =>
        (await _admin.GetFromJsonAsync<PagedResult<CandidateListItemDto>>($"/api/candidates?{query}"))!;
}
