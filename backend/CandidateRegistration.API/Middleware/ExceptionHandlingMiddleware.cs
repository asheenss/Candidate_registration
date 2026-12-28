using System.Diagnostics;
using CandidateRegistration.API.Data;
using CandidateRegistration.API.DTOs;
using CandidateRegistration.API.Validators;
using Microsoft.AspNetCore.Mvc;

namespace CandidateRegistration.API.Middleware;

/// <summary>Turns exceptions into problem-details responses that never include internal information.</summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("The client closed the connection before the request finished");
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var problem = ToProblem(ex);
            if (problem.Status >= StatusCodes.Status500InternalServerError)
            {
                logger.LogError(ex, "Request {Method} {Path} failed", context.Request.Method, context.Request.Path);
            }

            context.Response.Clear();
            context.Response.StatusCode = problem.Status!.Value;

            // Written directly because IProblemDetailsService drops the field errors of ValidationProblemDetails.
            problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
            await context.Response.WriteAsJsonAsync(
                problem, problem.GetType(), options: null, contentType: "application/problem+json");
        }
    }

    private static ProblemDetails ToProblem(Exception exception) => exception switch
    {
        CandidateValidationException e => new ValidationProblemDetails(e.Errors.ToDictionary())
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Please correct the highlighted fields.",
        },
        DuplicateCandidateException e => ToProblem(e),
        StorageUnavailableException => new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Candidate records are temporarily unavailable. Please try again shortly.",
        },
        BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => new ProblemDetails
        {
            Status = StatusCodes.Status413PayloadTooLarge,
            Title = "The uploaded file is too large.",
        },
        BadHttpRequestException e => new ProblemDetails
        {
            Status = e.StatusCode,
            Title = "The request could not be read.",
        },
        _ => new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Something went wrong. Please try again.",
        },
    };

    private static ValidationProblemDetails ToProblem(DuplicateCandidateException exception)
    {
        var errors = new Dictionary<string, string[]>();
        if (exception.SameEmail)
        {
            errors[nameof(CandidateCreateDto.Email)] = ["This email address is already registered."];
        }

        if (exception.SameMobileNumber)
        {
            errors[nameof(CandidateCreateDto.MobileNumber)] = ["This mobile number is already registered."];
        }

        var match = exception switch
        {
            { SameEmail: true, SameMobileNumber: true } => "email address and mobile number",
            { SameEmail: true } => "email address",
            _ => "mobile number",
        };
        return new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status409Conflict,
            Title = $"A registration with this {match} already exists.",
        };
    }
}
