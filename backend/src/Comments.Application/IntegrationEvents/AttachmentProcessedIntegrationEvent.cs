namespace Comments.Application.IntegrationEvents;

public sealed record AttachmentProcessedIntegrationEvent(
    Guid EventId,
    DateTime OccurredAt,
    long AttachmentId,
    long CommentId) : IIntegrationEvent
{
    public const string TypeName = "AttachmentProcessed.v1";

    public string EventType => TypeName;
}
