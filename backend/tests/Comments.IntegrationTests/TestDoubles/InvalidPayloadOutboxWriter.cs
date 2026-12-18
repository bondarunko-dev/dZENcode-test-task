using Comments.Application.Abstractions.Messaging;
using Comments.Application.IntegrationEvents;
using Comments.Infrastructure.Persistence;
using Comments.Infrastructure.Persistence.Outbox;

namespace Comments.IntegrationTests.TestDoubles;

internal sealed class InvalidPayloadOutboxWriter(
    CommentsDbContext context) : IOutboxWriter
{
    public void Add(IIntegrationEvent integrationEvent)
    {
        context.OutboxMessages.Add(
            OutboxMessage.Create(
                integrationEvent.EventId,
                integrationEvent.EventType,
                "invalid-json",
                integrationEvent.OccurredAt));
    }
}
