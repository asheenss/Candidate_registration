using System.Net;
using System.Net.Http.Json;
using CandidateRegistration.API.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace CandidateRegistration.API.Tests;

public sealed class PhotoTests : IDisposable
{
    private readonly PortalApi _api = new();

    public void Dispose() => _api.Dispose();

    public static TheoryData<string, string, byte[]> InvalidFiles => new()
    {
        { "me.svg", "image/svg+xml", "<svg onload='alert(1)'/>"u8.ToArray() },
        { "me.jpg", "text/html", PortalApi.Jpeg() },
        { "me.jpg", "image/jpeg", "<script></script>"u8.ToArray() },
        { "me.png", "image/png", PortalApi.Jpeg() },
        { "me.jpg", "image/jpeg", [] },
        { "me.jpg", "image/jpeg", PortalApi.Jpeg((2 * 1024 * 1024) + 1) },
    };

    [Theory(DisableDiscoveryEnumeration = true)]
    [MemberData(nameof(InvalidFiles))]
    public async Task Invalid_photo_is_rejected_and_not_stored(string name, string contentType, byte[] content)
    {
        var response = await PostAsync(PortalApi.FormWithPhoto(name, contentType, content));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Photo"], problem!.Errors.Keys);
        Assert.False(Directory.Exists(_api.PhotoDirectory));
    }

    [Fact]
    public async Task Administrator_can_see_the_photo_and_no_path_is_exposed()
    {
        var registration = await PostAsync(PortalApi.FormWithPhoto("../me.JPG", "image/jpeg", PortalApi.Jpeg(500)));
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        Assert.DoesNotContain("photos", await registration.Content.ReadAsStringAsync());
        var admin = await _api.CreateAdminClientAsync();

        var response = await admin.GetAsync("/api/candidates/CAND-0001/photo");

        Assert.Equal("image/jpeg", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(PortalApi.Jpeg(500), await response.Content.ReadAsByteArrayAsync());
        Assert.True((await admin.GetFromJsonAsync<CandidateResponseDto>("/api/candidates/CAND-0001"))!.HasPhoto);
        Assert.True((await admin.GetFromJsonAsync<PagedResult<CandidateListItemDto>>("/api/candidates"))!.Items[0].HasPhoto);
        Assert.DoesNotContain("photo", await admin.GetStringAsync("/api/candidates/export"), StringComparison.OrdinalIgnoreCase);
        Assert.Single(Directory.GetFiles(_api.PhotoDirectory));
    }

    [Fact]
    public async Task Photo_is_optional()
    {
        await PostAsync(PortalApi.Form());
        var admin = await _api.CreateAdminClientAsync();

        Assert.False((await admin.GetFromJsonAsync<CandidateResponseDto>("/api/candidates/CAND-0001"))!.HasPhoto);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/candidates/CAND-0001/photo")).StatusCode);
    }

    [Fact]
    public async Task Photo_is_removed_with_the_candidate_and_when_the_registration_is_a_duplicate()
    {
        await PostAsync(PortalApi.FormWithPhoto("me.jpg", "image/jpeg", PortalApi.Jpeg()));
        var duplicate = await PostAsync(PortalApi.FormWithPhoto("me.jpg", "image/jpeg", PortalApi.Jpeg()));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Single(Directory.GetFiles(_api.PhotoDirectory));

        await (await _api.CreateAdminClientAsync()).DeleteAsync("/api/candidates/CAND-0001");

        Assert.Empty(Directory.GetFiles(_api.PhotoDirectory));
    }

    private Task<HttpResponseMessage> PostAsync(HttpContent form) =>
        _api.CreateClient().PostAsync("/api/candidates", form);
}
