namespace Comments.Application.IntegrationEvents;

public interface IIntegrationEvent
{
    Guid EventId { get; }

    DateTime OccurredAt { get; }

    string EventType { get; }
}
