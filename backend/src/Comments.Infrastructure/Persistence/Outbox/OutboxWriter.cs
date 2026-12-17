using System.Text.Json;
using Comments.Application.Abstractions.Messaging;
using Comments.Application.IntegrationEvents;

namespace Comments.Infrastructure.Persistence.Outbox;

public sealed class OutboxWriter(
    CommentsDbContext dbContext) : IOutboxWriter
{
    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web);

    public void Add(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var payload = JsonSerializer.Serialize(
            integrationEvent,
            integrationEvent.GetType(),
            SerializerOptions);

        var message = OutboxMessage.Create(
            integrationEvent.EventId,
            integrationEvent.EventType,
            payload,
            integrationEvent.OccurredAt);

        dbContext.OutboxMessages.Add(message);
    }
}
