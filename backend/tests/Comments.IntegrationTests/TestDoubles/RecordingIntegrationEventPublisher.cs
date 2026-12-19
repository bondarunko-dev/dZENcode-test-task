using Comments.Application.Abstractions.Messaging;

namespace Comments.IntegrationTests.TestDoubles;

internal sealed class RecordingIntegrationEventPublisher
    : IIntegrationEventPublisher
{
    public sealed record PublishedEvent(
        Guid MessageId,
        string EventType,
        string Payload);

    public List<PublishedEvent> Attempts { get; } = [];

    public Exception? Failure { get; set; }

    public Func<CancellationToken, Task>? BeforeComplete { get; set; }

    public async Task PublishAsync(
        Guid messageId,
        string eventType,
        string payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Attempts.Add(
            new PublishedEvent(
                messageId,
                eventType,
                payload));

        if (BeforeComplete is not null)
        {
            await BeforeComplete(cancellationToken);
        }

        if (Failure is { } failure)
        {
            throw failure;
        }
    }
}
