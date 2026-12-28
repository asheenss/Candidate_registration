using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CandidateRegistration.API.Tests;

/// <summary>Runs the real API against its own temporary data folder.</summary>
public sealed class PortalApi : WebApplicationFactory<Program>
{
    public const string AdminPassword = "correct horse battery staple";
    private static readonly string AdminPasswordHash = AuthService.HashPassword(AdminPassword);

    public string DataDirectory { get; } = Directory.CreateTempSubdirectory("candidate-portal-tests-").FullName;
    public string CsvPath => Path.Combine(DataDirectory, "candidates.csv");
    public string ResumeDirectory => Path.Combine(DataDirectory, "resumes");
    public string PhotoDirectory => Path.Combine(DataDirectory, "photos");

    public Dictionary<string, string?> Settings { get; } = new()
    {
        ["Admin:PasswordHash"] = AdminPasswordHash,
        ["RateLimiting:RegistrationsPerMinute"] = "10000",
        ["RateLimiting:LoginsPerMinute"] = "10000",
        ["Cors:AllowedOrigins:0"] = "http://localhost:4200",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Storage:DataDirectory", DataDirectory);
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(DataDirectory))
        {
            Directory.Delete(DataDirectory, recursive: true);
        }
    }

    public async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto("admin", AdminPassword));
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }

    /// <summary>A different number each time, because a number can register only once.</summary>
    public static string NextMobileNumber() => $"+97155{Interlocked.Increment(ref _lastMobileNumber):D7}";

    private static int _lastMobileNumber;

    /// <summary>A valid registration. Override fields by name; null removes a field.</summary>
    public static MultipartFormDataContent Form(params (string Field, string? Value)[] overrides)
    {
        var fields = new Dictionary<string, string?>
        {
            ["firstName"] = "John",
            ["lastName"] = "Doe",
            ["dateOfBirth"] = "1990-05-10",
            ["gender"] = "Male",
            ["mobileNumber"] = NextMobileNumber(),
            ["email"] = "john@example.com",
            ["currentLocation"] = "Abu Dhabi",
            ["currentJobTitle"] = "Software Developer",
            ["currentCompany"] = "ABC Technologies",
            ["totalExperience"] = "8",
            ["noticePeriod"] = "30 Days",
            ["employmentStatus"] = "Currently Employed",
        };
        foreach (var (field, value) in overrides)
        {
            fields[field] = value;
        }

        var form = new MultipartFormDataContent();
        foreach (var (field, value) in fields.Where(f => f.Value is not null))
        {
            form.Add(new StringContent(value!), field);
        }

        return form;
    }

    public static MultipartFormDataContent FormWithResume(string fileName, string contentType, byte[] content) =>
        FormWithFile("resume", fileName, contentType, content);

    public static MultipartFormDataContent FormWithPhoto(string fileName, string contentType, byte[] content) =>
        FormWithFile("photo", fileName, contentType, content);

    private static MultipartFormDataContent FormWithFile(
        string field, string fileName, string contentType, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = Form();
        form.Add(file, field, fileName);
        return form;
    }

    public static byte[] Jpeg(int size = 100)
    {
        var content = new byte[size];
        new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }.CopyTo(content, 0);
        return content;
    }

    public static byte[] Pdf(string text = "sample resume") => Encoding.ASCII.GetBytes($"%PDF-1.7\n{text}");
}
