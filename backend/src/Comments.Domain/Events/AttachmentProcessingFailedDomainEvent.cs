using Comments.Domain.Common;

namespace Comments.Domain.Events;

public sealed record AttachmentProcessingFailedDomainEvent(
    Guid EventId,
    DateTime OccurredAt,
    long AttachmentId,
    long CommentId
) : IDomainEvent;
