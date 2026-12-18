using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Comments.Api.HealthChecks;

public sealed class RedisHealthCheck(
    IConnectionMultiplexer connection) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var database = connection.GetDatabase();

            var latency = await database
                .PingAsync()
                .WaitAsync(cancellationToken);

            return HealthCheckResult.Healthy(
                "Redis is available.",
                new Dictionary<string, object>
                {
                    ["latencyMilliseconds"] =
                        latency.TotalMilliseconds
                });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RedisException)
        {
            return HealthCheckResult.Unhealthy(
                "Redis is unavailable.");
        }
    }
}
