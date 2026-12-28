using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

namespace CandidateRegistration.API.Tests;

public sealed class ResumeTests : IDisposable
{
    private readonly PortalApi _api = new();

    public void Dispose() => _api.Dispose();

    public static TheoryData<string, string, byte[]> InvalidFiles => new()
    {
        { "cv.exe", "application/octet-stream", [0x4D, 0x5A, 0x90, 0x00] },
        { "cv.pdf.html", "text/html", "<script></script>"u8.ToArray() },
        { "cv.pdf", "text/html", PortalApi.Pdf() },
        { "cv.pdf", "application/pdf", "MZ not a pdf"u8.ToArray() },
        { "cv.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", PortalApi.Pdf() },
        { "cv.pdf", "application/pdf", [] },
        { "cv.pdf", "application/pdf", PortalApi.Pdf(new string('x', 5 * 1024 * 1024)) },
    };

    [Theory(DisableDiscoveryEnumeration = true)]
    [MemberData(nameof(InvalidFiles))]
    public async Task Invalid_file_is_rejected_and_not_stored(string name, string contentType, byte[] content)
    {
        var response = await _api.CreateClient().PostAsync(
            "/api/candidates", PortalApi.FormWithResume(name, contentType, content));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Resume"], problem!.Errors.Keys);
        Assert.False(Directory.Exists(_api.ResumeDirectory));
    }

    [Fact]
    public async Task Upload_over_the_request_limit_gets_a_clear_message()
    {
        var response = await _api.CreateClient().PostAsync("/api/candidates", PortalApi.FormWithResume(
            "cv.pdf", "application/pdf", PortalApi.Pdf(new string('x', 9 * 1024 * 1024))));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("The uploaded file is too large.", problem!.Title);
    }

    [Fact]
    public async Task Administrator_can_download_the_uploaded_resume()
    {
        var content = PortalApi.Pdf("my resume");
        await _api.CreateClient().PostAsync(
            "/api/candidates", PortalApi.FormWithResume("John's CV.pdf", "application/pdf", content));

        var response = await (await _api.CreateAdminClientAsync()).GetAsync("/api/candidates/CAND-0001/resume");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Contains("John's CV.pdf", response.Content.Headers.ContentDisposition.ToString());
        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Stored_file_name_does_not_come_from_the_user()
    {
        var response = await _api.CreateClient().PostAsync(
            "/api/candidates", PortalApi.FormWithResume("../../evil.pdf", "application/pdf", PortalApi.Pdf()));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = Assert.Single(Directory.GetFiles(_api.DataDirectory, "*.pdf", SearchOption.AllDirectories));
        Assert.Equal(_api.ResumeDirectory, Path.GetDirectoryName(stored));
        Assert.DoesNotContain("evil", stored);
    }

    [Fact]
    public async Task Resume_is_removed_when_the_registration_is_a_duplicate()
    {
        var client = _api.CreateClient();
        await client.PostAsync("/api/candidates", PortalApi.Form());

        var response = await client.PostAsync(
            "/api/candidates", PortalApi.FormWithResume("cv.pdf", "application/pdf", PortalApi.Pdf()));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(Directory.GetFiles(_api.ResumeDirectory));
    }

    [Fact]
    public async Task Candidate_without_a_resume_returns_not_found()
    {
        await _api.CreateClient().PostAsync("/api/candidates", PortalApi.Form());

        var response = await (await _api.CreateAdminClientAsync()).GetAsync("/api/candidates/CAND-0001/resume");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
