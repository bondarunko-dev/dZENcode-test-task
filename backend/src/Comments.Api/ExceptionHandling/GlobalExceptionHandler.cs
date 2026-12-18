using Comments.Application.Common.Exceptions;
using Comments.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Comments.Api.ExceptionHandling;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException &&
            httpContext.RequestAborted.IsCancellationRequested)
        {
            return false;
        }

        ProblemDetails problemDetails = exception switch
        {
            ValidationException validationException =>
                new HttpValidationProblemDetails(
                    validationException.Errors.ToDictionary(
                        item => item.Key,
                        item => item.Value))
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Validation failed."
                },

            DomainException domainException =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Domain validation failed.",
                    Detail = domainException.Message
                },

            NotFoundException notFoundException =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Resource not found.",
                    Detail = notFoundException.Message
                },

            ServiceUnavailableException unavailableException =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = "Service temporarily unavailable.",
                    Detail = unavailableException.Message
                },

            DbUpdateConcurrencyException =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Concurrency conflict.",
                    Detail = "The resource was modified by another operation."
                },

            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred."
            }
        };

        problemDetails.Instance = httpContext.Request.Path.Value;

        problemDetails.Extensions["traceId"] =
            httpContext.TraceIdentifier;

        httpContext.Response.StatusCode =
            problemDetails.Status!.Value;

        if (problemDetails.Status >= 500)
        {
            logger.LogError(
                exception,
                "Unhandled exception. TraceId: {TraceId}",
                httpContext.TraceIdentifier);
        }
        else
        {
            logger.LogDebug(
                "Request failed with status {StatusCode}. TraceId: {TraceId}",
                problemDetails.Status,
                httpContext.TraceIdentifier);
        }

        return await problemDetailsService.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problemDetails
            });
    }
}
