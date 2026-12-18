using StackExchange.Redis;
using Testcontainers.Redis;

namespace Comments.IntegrationTests.Fixtures;

public sealed class RedisFixture : IAsyncLifetime
{
    private readonly RedisContainer _container =
        new RedisBuilder(
            "redis:8-alpine@sha256:7c001f908c1ff6b7cb87fabf75dce17abea4de0f4a4a1e26d94a43a7c2a4ddb2")
            .Build();

    private ConnectionMultiplexer? _connection;

    public IConnectionMultiplexer Connection =>
        _connection ??
        throw new InvalidOperationException(
            "Redis fixture has not been initialized.");

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var options = ConfigurationOptions.Parse(
            _container.GetConnectionString());

        options.AbortOnConnectFail = true;
        options.ConnectTimeout = 5000;
        options.AsyncTimeout = 5000;
        options.SyncTimeout = 5000;

        _connection =
            await ConnectionMultiplexer.ConnectAsync(options);

        await _connection.GetDatabase().PingAsync();
    }

    public async Task DisposeAsync()
    {
        try
        {
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }
        }
        finally
        {
            await _container.DisposeAsync();
        }
    }
}
