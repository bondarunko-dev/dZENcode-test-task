using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Comments.Api.Security;

public static class RateLimitingDependencyInjection
{
    public static IServiceCollection AddApplicationRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(RateLimitingOptions.SectionName)
            .Get<RateLimitingOptions>()
            ?? new RateLimitingOptions();

        if (settings.CaptchaPermitLimit <= 0 ||
            settings.CommentWritePermitLimit <= 0 ||
            settings.CommentReadPermitLimit <= 0 ||
            settings.WindowSeconds <= 0 ||
            settings.SegmentsPerWindow <= 0 ||
            settings.SegmentsPerWindow > settings.WindowSeconds)
        {
            throw new InvalidOperationException(
                "Rate limiting configuration is invalid.");
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode =
                StatusCodes.Status429TooManyRequests;

            options.AddPolicy(
                RateLimitingPolicies.Captcha,
                context => CreatePartition(
                    context,
                    settings.CaptchaPermitLimit,
                    settings));

            options.AddPolicy(
                RateLimitingPolicies.CommentWrite,
                context => CreatePartition(
                    context,
                    settings.CommentWritePermitLimit,
                    settings));

            options.AddPolicy(
                RateLimitingPolicies.CommentRead,
                context => CreatePartition(
                    context,
                    settings.CommentReadPermitLimit,
                    settings));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;

                var retryAfter = context.Lease.TryGetMetadata(
                    MetadataName.RetryAfter,
                    out var retryAfterValue)
                    ? retryAfterValue
                    : TimeSpan.FromSeconds(settings.WindowSeconds);

                response.Headers["Retry-After"] =
                    Math.Max(
                        1,
                        (int)Math.Ceiling(retryAfter.TotalSeconds))
                    .ToString(CultureInfo.InvariantCulture);

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests.",
                    Detail = "Please wait before trying again.",
                    Instance = context.HttpContext.Request.Path.Value
                };

                problem.Extensions["traceId"] =
                    context.HttpContext.TraceIdentifier;

                await response.WriteAsJsonAsync(
                    problem,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };
        });

        return services;
    }

    private static RateLimitPartition<string> CreatePartition(
        HttpContext context,
        int permitLimit,
        RateLimitingOptions settings)
    {
        var address = context.Connection.RemoteIpAddress;

        if (address?.IsIPv4MappedToIPv6 == true)
        {
            address = address.MapToIPv4();
        }

        var partitionKey = address?.ToString() ?? "unknown";

        return RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey,
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(
                    settings.WindowSeconds),
                SegmentsPerWindow = settings.SegmentsPerWindow,
                QueueLimit = 0,
                QueueProcessingOrder =
                    QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true
            });
    }
}
