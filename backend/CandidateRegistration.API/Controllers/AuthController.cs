using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Models;
using CandidateRegistration.API.Services;
using CandidateRegistration.API.Setup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CandidateRegistration.API.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(
    IAuthService auth, IActivityService activity, ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>Signs in the administrator and returns a bearer token.</summary>
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [ProducesResponseType<LoginResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<LoginResponseDto>> Login(LoginRequestDto request)
    {
        if (!auth.IsConfigured)
        {
            return Problem(
                title: "Administrator sign-in has not been set up yet.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (auth.Login(request) is { } response)
        {
            logger.LogInformation("Administrator signed in");
            await activity.RecordAsync(ActivityActions.SignedIn, actor: ActivityActors.Administrator);
            return response;
        }

        // The user name is left out, because people sometimes type their password there.
        var address = HttpContext.Connection.RemoteIpAddress;
        logger.LogWarning("Failed sign-in attempt from {RemoteIp}", address);
        await activity.RecordAsync(ActivityActions.SignInFailed, details: address is null ? null : $"From {address}");
        return Problem(title: "The user name or password is incorrect.", statusCode: StatusCodes.Status401Unauthorized);
    }

    /// <summary>Notes in the activity log that the administrator signed out. The browser discards the token.</summary>
    [HttpPost("logout")]
    [Authorize(Roles = AuthService.AdminRole)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await activity.RecordAsync(ActivityActions.SignedOut);
        return NoContent();
    }
}
