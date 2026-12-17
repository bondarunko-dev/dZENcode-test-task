namespace Comments.Application.IntegrationEvents;

public sealed record AttachmentUploadedIntegrationEvent(
    Guid EventId,
    DateTime OccurredAt,
    long AttachmentId,
    long CommentId) : IIntegrationEvent
{
    public const string TypeName = "AttachmentUploaded.v1";

    public string EventType => TypeName;
}
