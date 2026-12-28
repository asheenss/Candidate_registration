using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Services;
using CandidateRegistration.API.Setup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CandidateRegistration.API.Controllers;

/// <summary>Registration is public. Everything else requires an administrator.</summary>
[ApiController]
[Route("api/candidates")]
[Authorize(Roles = AuthService.AdminRole)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CandidatesController(ICandidateService candidates, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>Registers a candidate and returns the saved details, including the new candidate ID.</summary>
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Registration)]
    [Consumes("multipart/form-data", "application/x-www-form-urlencoded")]
    [ProducesResponseType<CandidateResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CandidateResponseDto>> Register(
        [FromForm] CandidateCreateDto candidate, CancellationToken cancellationToken)
    {
        var saved = await candidates.RegisterAsync(candidate, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = saved.Id }, saved);
    }

    /// <summary>Lists candidates, with search, sorting and paging.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CandidateListItemDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<CandidateListItemDto>> Search(
        [FromQuery] CandidateQuery query, CancellationToken cancellationToken) =>
        candidates.SearchAsync(query, cancellationToken);

    /// <summary>Returns the dashboard totals.</summary>
    [HttpGet("statistics")]
    [ProducesResponseType<CandidateStatisticsDto>(StatusCodes.Status200OK)]
    public Task<CandidateStatisticsDto> Statistics(CancellationToken cancellationToken) =>
        candidates.GetStatisticsAsync(cancellationToken);

    /// <summary>Downloads all candidates as a CSV file.</summary>
    [HttpGet("export")]
    [Produces("text/csv")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    public async Task<FileContentResult> Export(CancellationToken cancellationToken) =>
        File(await candidates.ExportAsync(cancellationToken), "text/csv; charset=utf-8",
            $"candidates-{timeProvider.GetUtcNow():yyyy-MM-dd}.csv");

    /// <summary>Returns one candidate's complete details.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<CandidateResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateResponseDto>> GetById(string id, CancellationToken cancellationToken) =>
        await candidates.GetByIdAsync(id, cancellationToken) is { } candidate ? candidate : NotFound();

    /// <summary>Shortlists, selects or rejects a candidate, or moves them back to New.</summary>
    [HttpPut("{id}/status")]
    [ProducesResponseType<CandidateResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateResponseDto>> SetStatus(
        string id, CandidateStatusDto body, CancellationToken cancellationToken) =>
        await candidates.SetStatusAsync(id, body.Status, cancellationToken) is { } candidate ? candidate : NotFound();

    /// <summary>Permanently deletes a candidate's details, resume and photo.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken) =>
        await candidates.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();

    /// <summary>Downloads a candidate's resume.</summary>
    [HttpGet("{id}/resume")]
    [Produces("application/octet-stream")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resume(string id, CancellationToken cancellationToken) =>
        await candidates.GetResumeAsync(id, cancellationToken) is { } resume
            ? File(resume.Content, resume.ContentType, resume.FileName)
            : NotFound();

    /// <summary>Notes in the activity log that a candidate's ID card was downloaded. The browser makes the card.</summary>
    [HttpPost("{id}/id-card-downloads")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordIdCardDownload(string id, CancellationToken cancellationToken) =>
        await candidates.RecordIdCardDownloadAsync(id, cancellationToken) ? NoContent() : NotFound();

    /// <summary>Returns a candidate's photo.</summary>
    [HttpGet("{id}/photo")]
    [Produces("image/jpeg", "image/png")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Photo(string id, CancellationToken cancellationToken) =>
        await candidates.GetPhotoAsync(id, cancellationToken) is { } photo
            ? File(photo.Content, photo.ContentType)
            : NotFound();
}
