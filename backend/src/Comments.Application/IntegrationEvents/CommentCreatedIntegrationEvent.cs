namespace Comments.Application.IntegrationEvents;

public sealed record CommentCreatedIntegrationEvent(
    Guid EventId,
    DateTime OccurredAt,
    long CommentId,
    long? ParentCommentId) : IIntegrationEvent
{
    public const string TypeName = "CommentCreated.v1";

    public string EventType => TypeName;
}
