using System.Text;
using Comments.Application.Abstractions.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Comments.Infrastructure.Messaging.RabbitMq;

public sealed class RabbitMqEventPublisher(
    ConnectionFactory connectionFactory,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqEventPublisher> logger)
    : IIntegrationEventPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(
        Guid messageId,
        string eventType,
        string payload,
        CancellationToken cancellationToken = default)
    {
        if (messageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Message ID cannot be empty.",
                nameof(messageId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);

        await _gate.WaitAsync(cancellationToken);

        try
        {
            using var timeout =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeout.CancelAfter(
                TimeSpan.FromSeconds(
                    options.Value.PublishTimeoutSeconds));

            var channel = await GetChannelAsync(
                timeout.Token);

            var properties = new BasicProperties
            {
                MessageId = messageId.ToString("D"),
                Type = eventType,
                ContentType = "application/json",
                ContentEncoding = "utf-8",
                Persistent = true
            };

            var body = Encoding.UTF8.GetBytes(payload);

            await channel.BasicPublishAsync(
                exchange: RabbitMqTopology.ExchangeName,
                routingKey: eventType,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: timeout.Token);

            logger.LogDebug(
                "Integration event {MessageId} of type {EventType} published.",
                messageId,
                eventType);
        }
        catch
        {
            await ResetConnectionAsync();

            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IChannel> GetChannelAsync(
        CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } &&
            _channel is { IsOpen: true })
        {
            return _channel;
        }

        await ResetConnectionAsync();

        _connection = await connectionFactory
            .CreateConnectionAsync(cancellationToken);

        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        _channel = await _connection.CreateChannelAsync(
            channelOptions,
            cancellationToken);

        await RabbitMqTopology.DeclareAsync(
            _channel,
            cancellationToken);

        logger.LogInformation(
            "RabbitMQ publisher connected and topology initialized.");

        return _channel;
    }

    private async Task ResetConnectionAsync()
    {
        var channel = _channel;
        var connection = _connection;

        _channel = null;
        _connection = null;

        if (channel is not null)
        {
            try
            {
                await channel.DisposeAsync();
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Unable to dispose RabbitMQ channel.");
            }
        }

        if (connection is not null)
        {
            try
            {
                await connection.DisposeAsync();
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Unable to dispose RabbitMQ connection.");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();

        try
        {
            await ResetConnectionAsync();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}
