using Comments.Domain.Common;

namespace Comments.Domain.Events;

public sealed record AttachmentUploadedDomainEvent(
    Guid EventId,
    DateTime OccurredAt,
    long AttachmentId,
    long CommentId
) : IDomainEvent;
