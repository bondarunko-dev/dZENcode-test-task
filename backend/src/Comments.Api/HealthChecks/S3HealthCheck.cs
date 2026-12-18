using Comments.Application.Abstractions.Storage;
using Comments.Application.Common.Exceptions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Comments.Api.HealthChecks;

public sealed class S3HealthCheck(
    IFileStorage storage) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await storage.CheckAvailabilityAsync(
                cancellationToken);

            return HealthCheckResult.Healthy(
                "Object storage is available.");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ServiceUnavailableException)
        {
            return HealthCheckResult.Unhealthy(
                "Object storage is unavailable.");
        }
    }
}
