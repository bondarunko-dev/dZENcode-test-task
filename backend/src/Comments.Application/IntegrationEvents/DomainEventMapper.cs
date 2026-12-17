using Comments.Domain.Common;
using Comments.Domain.Events;

namespace Comments.Application.IntegrationEvents;

public sealed class DomainEventMapper
{
    public IIntegrationEvent Map(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return domainEvent switch
        {
            CommentCreatedDomainEvent e =>
                new CommentCreatedIntegrationEvent(
                    e.EventId,
                    e.OccurredAt,
                    e.CommentId,
                    e.ParentCommentId),

            AttachmentUploadedDomainEvent e =>
                new AttachmentUploadedIntegrationEvent(
                    e.EventId,
                    e.OccurredAt,
                    e.AttachmentId,
                    e.CommentId),

            AttachmentProcessedDomainEvent e =>
                new AttachmentProcessedIntegrationEvent(
                    e.EventId,
                    e.OccurredAt,
                    e.AttachmentId,
                    e.CommentId),

            AttachmentProcessingFailedDomainEvent e =>
                new AttachmentProcessingFailedIntegrationEvent(
                    e.EventId,
                    e.OccurredAt,
                    e.AttachmentId,
                    e.CommentId),

            _ => throw new NotSupportedException(
                $"Unsupported domain event: {domainEvent.GetType().Name}")
        };
    }
}
