namespace Comments.Infrastructure.Redis;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string ConnectionString { get; init; } = string.Empty;

    public int Database { get; init; }

    public string ClientName { get; init; } = "comments-api";

    public int ConnectTimeoutMilliseconds { get; init; } = 5000;

    public int AsyncTimeoutMilliseconds { get; init; } = 3000;

    public int SyncTimeoutMilliseconds { get; init; } = 3000;

    public int ConnectRetry { get; init; } = 3;
}
