using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CandidateRegistration.API.Controllers;

[ApiController]
[Route("api/activity")]
[Authorize(Roles = AuthService.AdminRole)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ActivityController(IActivityService activity) : ControllerBase
{
    /// <summary>Lists what administrators and visitors did, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ActivityEntryDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<ActivityEntryDto>> Search(
        [FromQuery] ActivityQuery query, CancellationToken cancellationToken) =>
        activity.SearchAsync(query, cancellationToken);
}
