using Comments.Application.Abstractions.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Comments.Infrastructure.Messaging.RabbitMq;

public static class RabbitMqDependencyInjection
{
    public static IServiceCollection AddRabbitMqInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string clientName = "comments-worker")
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(
                RabbitMqOptions.SectionName))
            .Validate(
                options =>
                    !string.IsNullOrWhiteSpace(options.HostName) &&
                    !string.IsNullOrWhiteSpace(options.VirtualHost) &&
                    !string.IsNullOrWhiteSpace(options.UserName) &&
                    !string.IsNullOrWhiteSpace(options.Password),
                "RabbitMQ connection settings are required.")
            .Validate(
                options =>
                    options.Port is > 0 and <= 65535 &&
                    options.ConnectionTimeoutSeconds > 0 &&
                    options.PublishTimeoutSeconds > 0,
                "RabbitMQ connection settings are invalid.")
            .ValidateOnStart();

        services.AddSingleton<ConnectionFactory>(provider =>
        {
            var options = provider
                .GetRequiredService<IOptions<RabbitMqOptions>>()
                .Value;

            return new ConnectionFactory
            {
                HostName = options.HostName,
                Port = options.Port,
                VirtualHost = options.VirtualHost,
                UserName = options.UserName,
                Password = options.Password,
                ClientProvidedName = clientName,
                AutomaticRecoveryEnabled = false,
                RequestedHeartbeat = TimeSpan.FromSeconds(15),
                RequestedConnectionTimeout =
                    TimeSpan.FromSeconds(
                        options.ConnectionTimeoutSeconds),
                ContinuationTimeout =
                    TimeSpan.FromSeconds(
                        options.PublishTimeoutSeconds)
            };
        });

        services.AddSingleton<
            IIntegrationEventPublisher,
            RabbitMqEventPublisher>();

        return services;
    }
}
