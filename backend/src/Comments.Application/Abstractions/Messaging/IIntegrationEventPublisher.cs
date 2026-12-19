namespace Comments.Application.Abstractions.Messaging;

public interface IIntegrationEventPublisher
{
    Task PublishAsync(
        Guid messageId,
        string eventType,
        string payload,
        CancellationToken cancellationToken = default);
}
