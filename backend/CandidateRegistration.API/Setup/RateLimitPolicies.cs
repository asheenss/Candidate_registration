using System.Globalization;
using System.Threading.RateLimiting;
using CandidateRegistration.API.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace CandidateRegistration.API.Setup;

/// <summary>Per-client limits for the endpoints that anyone can call.</summary>
public static class RateLimitPolicies
{
    public const string Registration = "registration";
    public const string Login = "login";

    public static IServiceCollection AddPublicEndpointRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Registration, context => PerMinute(context, o => o.RegistrationsPerMinute));
            options.AddPolicy(Login, context => PerMinute(context, o => o.LoginsPerMinute));
            options.OnRejected = async (rejected, _) =>
            {
                var context = rejected.HttpContext;
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new()
                {
                    HttpContext = context,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many attempts. Please wait a minute and try again.",
                    },
                });
            };
        });

    private static RateLimitPartition<string> PerMinute(HttpContext context, Func<RateLimitOptions, int> limit)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit(options), Window = TimeSpan.FromMinutes(1) });
    }
}
