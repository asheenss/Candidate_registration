using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Tests;

public sealed class AccessTests : IDisposable
{
    private readonly PortalApi _api = new();

    public void Dispose() => _api.Dispose();

    [Theory]
    [InlineData("/api/candidates")]
    [InlineData("/api/candidates/CAND-0001")]
    [InlineData("/api/candidates/CAND-0001/resume")]
    [InlineData("/api/candidates/CAND-0001/photo")]
    [InlineData("/api/candidates/export")]
    [InlineData("/api/candidates/statistics")]
    [InlineData("/api/activity")]
    public async Task Administrative_endpoint_requires_a_valid_token(string url)
    {
        var client = _api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("PUT", "/api/candidates/CAND-0001/status")]
    [InlineData("DELETE", "/api/candidates/CAND-0001")]
    [InlineData("POST", "/api/candidates/CAND-0001/id-card-downloads")]
    [InlineData("POST", "/api/auth/logout")]
    public async Task Changing_a_candidate_requires_an_administrator(string method, string url)
    {
        var client = _api.CreateClient();
        await client.PostAsync("/api/candidates", PortalApi.Form());
        var before = await File.ReadAllTextAsync(_api.CsvPath);

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(new CandidateStatusDto("Rejected")),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(before, await File.ReadAllTextAsync(_api.CsvPath));
    }

    [Theory]
    [InlineData("admin", "wrong password")]
    [InlineData("someone", PortalApi.AdminPassword)]
    [InlineData(null, null)]
    public async Task Wrong_credentials_are_rejected(string? username, string? password)
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequestDto(username, password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sign_in_is_unavailable_until_a_password_is_set()
    {
        _api.Settings["Admin:PasswordHash"] = "";

        var response = await _api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequestDto("admin", ""));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Sign_in_attempts_are_rate_limited()
    {
        _api.Settings["RateLimiting:LoginsPerMinute"] = "2";
        var client = _api.CreateClient();
        var wrong = new LoginRequestDto("admin", "wrong password");
        await client.PostAsJsonAsync("/api/auth/login", wrong);
        await client.PostAsJsonAsync("/api/auth/login", wrong);

        var third = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto("admin", PortalApi.AdminPassword));

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Theory]
    [InlineData("http://localhost:4200", "POST", true)]
    [InlineData("http://localhost:4200", "PUT", true)]
    [InlineData("http://localhost:4200", "DELETE", true)]
    [InlineData("https://evil.example", "POST", false)]
    public async Task Only_configured_origins_are_allowed(string origin, string method, bool allowed)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/candidates");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);

        var response = await _api.CreateClient().SendAsync(request);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Methods", out var methods) &&
            string.Join(',', methods).Contains(method));
    }
}
