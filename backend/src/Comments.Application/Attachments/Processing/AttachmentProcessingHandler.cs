using Comments.Application.Abstractions.Messaging;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.Abstractions.Storage;
using Comments.Application.IntegrationEvents;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Comments.Application.Attachments.Processing;

public sealed class AttachmentProcessingHandler(
    IAttachmentProcessingRepository repository,
    IFileStorage fileStorage,
    IImageProcessor imageProcessor,
    IOutboxWriter outboxWriter,
    DomainEventMapper eventMapper,
    TimeProvider timeProvider,
    ILogger<AttachmentProcessingHandler> logger)
{
    public async Task HandleAsync(
        Attachment attachment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        if (attachment.Status != AttachmentStatus.Processing)
        {
            throw new InvalidOperationException(
                "The attachment must be claimed before processing.");
        }

        string? attemptObjectKey = null;
        string processedObjectKey;
        long processedSize;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var original = await fileStorage.DownloadAsync(
                attachment.OriginalObjectKey,
                cancellationToken);

            if (original is null)
            {
                throw new InvalidDataException(
                    "The original attachment was not found.");
            }

            if (original.ContentLength != attachment.OriginalSize)
            {
                throw new InvalidDataException(
                    "The original attachment size does not match metadata.");
            }

            if (attachment.ContentType == "text/plain")
            {
                processedObjectKey = attachment.OriginalObjectKey;
                processedSize = attachment.OriginalSize;
            }
            else
            {
                var processed = imageProcessor.Process(
                    original.Content,
                    attachment.ContentType,
                    cancellationToken);

                attemptObjectKey =
                    $"processed/{attachment.Id}/{Guid.NewGuid():N}" +
                    processed.Extension;

                using var content = new MemoryStream(
                    processed.Content,
                    writable: false);

                await fileStorage.UploadAsync(
                    attemptObjectKey,
                    content,
                    processed.ContentType,
                    cancellationToken);

                processedObjectKey = attemptObjectKey;
                processedSize = processed.Length;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            await TryDeleteAttemptAsync(attemptObjectKey);
            throw;
        }
        catch (Exception exception)
        {
            await TryDeleteAttemptAsync(attemptObjectKey);

            await RegisterFailureAsync(
                attachment,
                exception,
                cancellationToken);

            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (attachment.ProcessingStartedAt is not { } startedAt ||
            utcNow - startedAt >= AttachmentProcessingPolicy.LeaseDuration)
        {
            await TryDeleteAttemptAsync(attemptObjectKey);

            logger.LogWarning(
                "Processing lease expired for attachment {AttachmentId}.",
                attachment.Id);

            return;
        }

        attachment.Complete(
            processedObjectKey,
            processedSize,
            utcNow);

        AddDomainEvents(attachment);

        bool saved;

        try
        {
            saved = await repository.TrySaveChangesAsync(
                cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Unable to confirm completion of attachment {AttachmentId}. " +
                "Object {ObjectKey} retained for reconciliation.",
                attachment.Id,
                processedObjectKey);

            throw;
        }

        if (!saved)
        {
            await TryDeleteAttemptAsync(attemptObjectKey);

            logger.LogWarning(
                "Concurrent update prevented completion of attachment {AttachmentId}.",
                attachment.Id);

            return;
        }

        attachment.ClearDomainEvents();

        logger.LogInformation(
            "Attachment {AttachmentId} processed successfully. " +
            "Attempt: {Attempt}. Original size: {OriginalSize}. " +
            "Processed size: {ProcessedSize}.",
            attachment.Id,
            attachment.ProcessingAttempts,
            attachment.OriginalSize,
            processedSize);
    }

    private async Task RegisterFailureAsync(
        Attachment attachment,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (attachment.ProcessingStartedAt is not { } startedAt ||
            utcNow - startedAt >= AttachmentProcessingPolicy.LeaseDuration)
        {
            return;
        }

        var permanent =
            exception is InvalidDataException or NotSupportedException ||
            attachment.ProcessingAttempts >=
                AttachmentProcessingPolicy.MaxAttempts;

        var errorMessage = permanent
            ? "Attachment processing failed permanently."
            : "Attachment processing failed. A retry is scheduled.";

        DateTime? nextAttemptAt = permanent
            ? null
            : utcNow + AttachmentProcessingPolicy.GetRetryDelay(
                attachment.ProcessingAttempts);

        attachment.Fail(
            errorMessage,
            permanent,
            utcNow,
            nextAttemptAt);

        AddDomainEvents(attachment);

        if (await repository.TrySaveChangesAsync(cancellationToken))
        {
            attachment.ClearDomainEvents();
        }

        logger.LogWarning(
            exception,
            "Attachment {AttachmentId} processing failed. " +
            "Attempt: {Attempt}. Permanent: {Permanent}.",
            attachment.Id,
            attachment.ProcessingAttempts,
            permanent);
    }

    private void AddDomainEvents(Attachment attachment)
    {
        foreach (var domainEvent in attachment.DomainEvents)
        {
            outboxWriter.Add(eventMapper.Map(domainEvent));
        }
    }

    private async Task TryDeleteAttemptAsync(string? objectKey)
    {
        if (objectKey is null)
        {
            return;
        }

        try
        {
            using var timeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(15));

            await fileStorage.DeleteAsync(
                objectKey,
                timeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Unable to delete temporary attachment object {ObjectKey}.",
                objectKey);
        }
    }
}
