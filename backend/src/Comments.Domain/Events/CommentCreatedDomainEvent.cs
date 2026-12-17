using Comments.Domain.Common;

namespace Comments.Domain.Events;

public sealed record CommentCreatedDomainEvent(
    Guid EventId,
    DateTime OccurredAt,
    long CommentId,
    long? ParentCommentId
) : IDomainEvent;
