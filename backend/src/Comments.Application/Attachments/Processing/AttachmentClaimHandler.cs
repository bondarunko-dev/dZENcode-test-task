using Comments.Application.Abstractions.Messaging;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.IntegrationEvents;
using Comments.Domain.Entities;

namespace Comments.Application.Attachments.Processing;

public sealed class AttachmentClaimHandler(
    IAttachmentProcessingRepository repository,
    IOutboxWriter outboxWriter,
    DomainEventMapper eventMapper,
    TimeProvider timeProvider)
{
    public async Task<Attachment?> ClaimAsync(
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var expirationThreshold =
            utcNow - AttachmentProcessingPolicy.LeaseDuration;

        var attachment = await repository.GetNextExpiredAsync(
            expirationThreshold,
            cancellationToken);

        if (attachment is not null)
        {
            if (attachment.ProcessingAttempts >=
                AttachmentProcessingPolicy.MaxAttempts)
            {
                attachment.Fail(
                    "Processing lease expired after the final attempt.",
                    true,
                    utcNow);

                foreach (var domainEvent in attachment.DomainEvents)
                {
                    outboxWriter.Add(eventMapper.Map(domainEvent));
                }

                if (await repository.TrySaveChangesAsync(
                    cancellationToken))
                {
                    attachment.ClearDomainEvents();
                }

                return null;
            }

            attachment.RecoverProcessing();
        }
        else
        {
            attachment = await repository.GetNextRetryableAsync(
                utcNow,
                cancellationToken);

            if (attachment is not null)
            {
                attachment.Retry(utcNow);
            }
            else
            {
                attachment = await repository.GetNextPendingAsync(
                    cancellationToken);
            }
        }

        if (attachment is null)
        {
            return null;
        }

        attachment.StartProcessing(utcNow);

        var claimed = await repository.TrySaveChangesAsync(
            cancellationToken);

        return claimed ? attachment : null;
    }
}
