using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Comments.Infrastructure.Redis;

public static class RedisDependencyInjection
{
    public static IServiceCollection AddRedisInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(
                    options.ConnectionString),
                "Redis connection string is required.")
            .Validate(
                options => options.Database >= 0,
                "Redis database must be non-negative.")
            .Validate(
                options =>
                    options.ConnectTimeoutMilliseconds > 0 &&
                    options.AsyncTimeoutMilliseconds > 0 &&
                    options.SyncTimeoutMilliseconds > 0 &&
                    options.ConnectRetry >= 0,
                "Redis timeout and retry settings are invalid.")
            .ValidateOnStart();

        services.AddSingleton<IConnectionMultiplexer>(
            serviceProvider =>
            {
                var options = serviceProvider
                    .GetRequiredService<IOptions<RedisOptions>>()
                    .Value;

                var configurationOptions =
                    ConfigurationOptions.Parse(
                        options.ConnectionString);

                configurationOptions.AbortOnConnectFail = false;
                configurationOptions.ConnectTimeout =
                    options.ConnectTimeoutMilliseconds;
                configurationOptions.AsyncTimeout =
                    options.AsyncTimeoutMilliseconds;
                configurationOptions.SyncTimeout =
                    options.SyncTimeoutMilliseconds;
                configurationOptions.ConnectRetry =
                    options.ConnectRetry;
                configurationOptions.DefaultDatabase =
                    options.Database;
                configurationOptions.ClientName =
                    options.ClientName;

                return ConnectionMultiplexer.Connect(
                    configurationOptions);
            });

        return services;
    }
}
