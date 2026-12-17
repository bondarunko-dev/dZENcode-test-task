namespace Comments.Application.IntegrationEvents;

public sealed record AttachmentProcessingFailedIntegrationEvent(
    Guid EventId,
    DateTime OccurredAt,
    long AttachmentId,
    long CommentId) : IIntegrationEvent
{
    public const string TypeName = "AttachmentProcessingFailed.v1";

    public string EventType => TypeName;
}
