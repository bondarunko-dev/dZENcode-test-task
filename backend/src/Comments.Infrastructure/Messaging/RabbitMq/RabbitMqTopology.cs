using RabbitMQ.Client;

namespace Comments.Infrastructure.Messaging.RabbitMq;

public static class RabbitMqTopology
{
    public const string ExchangeName = "comments.events";

    public const string NotificationQueueName =
        "comments.notifications";

    public const string NotificationBindingKey = "#";

    public static async Task DeclareAsync(
        IChannel channel,
        CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: NotificationQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: NotificationQueueName,
            exchange: ExchangeName,
            routingKey: NotificationBindingKey,
            arguments: null,
            cancellationToken: cancellationToken);
    }
}
