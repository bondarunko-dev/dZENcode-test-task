using Comments.Api.Hubs;
using Comments.Application.Abstractions.Caching;
using Comments.Application.IntegrationEvents;
using Comments.Infrastructure.Messaging.RabbitMq;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Comments.Api.Realtime;

public sealed class RabbitMqNotificationConsumer(
    ConnectionFactory connectionFactory,
    IHubContext<CommentsHub> hubContext,
    ICommentListCacheInvalidator cacheInvalidator,
    ILogger<RabbitMqNotificationConsumer> logger)
    : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay =
        TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "RabbitMQ notification consumer started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "RabbitMQ notification consumer disconnected.");
            }

            try
            {
                await Task.Delay(
                    ReconnectDelay,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        logger.LogInformation(
            "RabbitMQ notification consumer stopped.");
    }

    private async Task ConsumeAsync(
        CancellationToken stoppingToken)
    {
        await using var connection =
            await connectionFactory.CreateConnectionAsync(
                stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

        var disconnected =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        connection.ConnectionShutdownAsync += (_, _) =>
        {
            disconnected.TrySetResult(true);
            return Task.CompletedTask;
        };

        await RabbitMqTopology.DeclareAsync(
            channel,
            stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer =
            new AsyncEventingBasicConsumer(channel);

        consumer.ShutdownAsync += (_, _) =>
        {
            disconnected.TrySetResult(true);
            return Task.CompletedTask;
        };

        consumer.UnregisteredAsync += (_, _) =>
        {
            disconnected.TrySetResult(true);
            return Task.CompletedTask;
        };

        consumer.ReceivedAsync += (_, delivery) =>
            HandleDeliveryAsync(
                channel,
                delivery,
                disconnected,
                stoppingToken);

        await channel.BasicConsumeAsync(
            queue: RabbitMqTopology.NotificationQueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "RabbitMQ notification consumer connected.");

        await disconnected.Task.WaitAsync(
            stoppingToken);
    }

    private async Task HandleDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        TaskCompletionSource<bool> disconnected,
        CancellationToken cancellationToken)
    {
        try
        {
            var notification =
                CommentChangeNotification.Parse(
                    delivery.RoutingKey,
                    delivery.Body.Span);

            if (notification is null)
            {
                logger.LogWarning(
                    "Unsupported or invalid notification: {RoutingKey}.",
                    delivery.RoutingKey);

                await channel.BasicRejectAsync(
                    deliveryTag: delivery.DeliveryTag,
                    requeue: false,
                    cancellationToken: cancellationToken);

                return;
            }

            if (notification.EventType ==
                CommentCreatedIntegrationEvent.TypeName)
            {
                await cacheInvalidator.InvalidateAsync();
            }

            await hubContext.Clients.All.SendAsync(
                "CommentChanged",
                notification,
                cancellationToken);

            await channel.BasicAckAsync(
                deliveryTag: delivery.DeliveryTag,
                multiple: false,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            disconnected.TrySetResult(true);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Notification delivery failed. Consumer will reconnect.");

            disconnected.TrySetResult(true);
        }
    }
}
