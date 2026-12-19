namespace Comments.Infrastructure.Messaging.RabbitMq;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; init; } = string.Empty;

    public int Port { get; init; } = 5672;

    public string VirtualHost { get; init; } = "comments";

    public string UserName { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public int ConnectionTimeoutSeconds { get; init; } = 5;

    public int PublishTimeoutSeconds { get; init; } = 10;
}
