using Comments.Domain.Common;
using Comments.Domain.Enums;
using Comments.Domain.Events;
using Comments.Domain.Exceptions;

namespace Comments.Domain.Entities;

public sealed class Attachment : Entity
{
    public const int MaxFileNameLength = 255;
    public const int MaxContentTypeLength = 100;
    public const int MaxObjectKeyLength = 1024;
    public const int MaxErrorMessageLength = 2000;

    private bool _uploadedEventRegistered;

    public long CommentId { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public string OriginalObjectKey { get; private set; } = null!;

    public string? ProcessedObjectKey { get; private set; }

    public long OriginalSize { get; private set; }

    public long? ProcessedSize { get; private set; }

    public AttachmentStatus Status { get; private set; }

    public int ProcessingAttempts { get; private set; }

    public DateTime? NextAttemptAt { get; private set; }

    public DateTime? ProcessingStartedAt { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public string? ErrorMessage { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public Comment Comment { get; private set; } = null!;

    private Attachment()
    {
    }

    public static Attachment Create(
        Comment comment,
        string fileName,
        string contentType,
        string originalObjectKey,
        long originalSize,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(comment);

        EnsureUtc(utcNow);

        ValidateRequiredString(
            fileName,
            MaxFileNameLength,
            nameof(fileName));

        ValidateRequiredString(
            contentType,
            MaxContentTypeLength,
            nameof(contentType));

        ValidateRequiredString(
            originalObjectKey,
            MaxObjectKeyLength,
            nameof(originalObjectKey));

        if (originalSize <= 0)
        {
            throw new DomainException(
                "Original file size must be greater than zero.");
        }

        return new Attachment
        {
            Comment = comment,
            CommentId = comment.Id,
            FileName = fileName,
            ContentType = contentType,
            OriginalObjectKey = originalObjectKey,
            OriginalSize = originalSize,
            Status = AttachmentStatus.Pending,
            ProcessingAttempts = 0,
            CreatedAt = utcNow
        };
    }

    public void RegisterUploaded()
    {
        EnsurePersisted();
        EnsureStatus(AttachmentStatus.Pending);

        if (_uploadedEventRegistered)
        {
            throw new DomainException(
                "Attachment upload event has already been registered.");
        }

        RaiseDomainEvent(
            new AttachmentUploadedDomainEvent(
                Guid.NewGuid(),
                CreatedAt,
                Id,
                CommentId));

        _uploadedEventRegistered = true;
    }

    public void StartProcessing(DateTime utcNow)
    {
        EnsureStatus(AttachmentStatus.Pending);
        EnsureUtc(utcNow);

        ProcessingAttempts = checked(ProcessingAttempts + 1);

        Status = AttachmentStatus.Processing;
        ProcessingStartedAt = utcNow;
        NextAttemptAt = null;
        ErrorMessage = null;
    }

    public void Complete(
        string processedObjectKey,
        long processedSize,
        DateTime utcNow)
    {
        EnsureStatus(AttachmentStatus.Processing);
        EnsurePersisted();
        EnsureUtc(utcNow);

        ValidateRequiredString(
            processedObjectKey,
            MaxObjectKeyLength,
            nameof(processedObjectKey));

        if (processedSize <= 0)
        {
            throw new DomainException(
                "Processed file size must be greater than zero.");
        }

        ProcessedObjectKey = processedObjectKey;
        ProcessedSize = processedSize;
        ProcessedAt = utcNow;

        ProcessingStartedAt = null;
        NextAttemptAt = null;
        ErrorMessage = null;

        Status = AttachmentStatus.Ready;

        RaiseDomainEvent(
            new AttachmentProcessedDomainEvent(
                Guid.NewGuid(),
                utcNow,
                Id,
                CommentId));
    }

    public void Fail(
        string errorMessage,
        bool isPermanent,
        DateTime utcNow,
        DateTime? nextAttemptAt = null)
    {
        EnsureStatus(AttachmentStatus.Processing);
        EnsureUtc(utcNow);

        ValidateRequiredString(
            errorMessage,
            MaxErrorMessageLength,
            nameof(errorMessage));

        if (isPermanent)
        {
            EnsurePersisted();

            if (nextAttemptAt.HasValue)
            {
                throw new DomainException(
                    "Permanent failure cannot have a next attempt date.");
            }
        }
        else
        {
            if (!nextAttemptAt.HasValue)
            {
                throw new DomainException(
                    "Next attempt date is required for retryable failure.");
            }

            EnsureUtc(nextAttemptAt.Value);

            if (nextAttemptAt.Value <= utcNow)
            {
                throw new DomainException(
                    "Next attempt date must be in the future.");
            }
        }

        ErrorMessage = errorMessage;
        ProcessingStartedAt = null;
        NextAttemptAt = nextAttemptAt;

        Status = isPermanent
            ? AttachmentStatus.Failed
            : AttachmentStatus.RetryableFailed;

        if (isPermanent)
        {
            RaiseDomainEvent(
                new AttachmentProcessingFailedDomainEvent(
                    Guid.NewGuid(),
                    utcNow,
                    Id,
                    CommentId));
        }
    }

    public void Retry(DateTime utcNow)
    {
        EnsureStatus(AttachmentStatus.RetryableFailed);
        EnsureUtc(utcNow);

        if (!NextAttemptAt.HasValue)
        {
            throw new DomainException(
                "Next attempt date is not assigned.");
        }

        if (NextAttemptAt.Value > utcNow)
        {
            throw new DomainException(
                "Next processing attempt is not yet allowed.");
        }

        ResetProcessing();
    }

    public void RecoverProcessing()
    {
        EnsureStatus(AttachmentStatus.Processing);

        ResetProcessing();
    }

    private void ResetProcessing()
    {
        Status = AttachmentStatus.Pending;

        ProcessingStartedAt = null;
        ProcessedAt = null;
        ProcessedObjectKey = null;
        ProcessedSize = null;
        NextAttemptAt = null;
        ErrorMessage = null;
    }

    private void EnsurePersisted()
    {
        if (Id <= 0 || CommentId <= 0)
        {
            throw new DomainException(
                "Attachment and comment IDs must be assigned.");
        }
    }

    private void EnsureStatus(
        AttachmentStatus expectedStatus)
    {
        if (Status != expectedStatus)
        {
            throw new DomainException(
                $"Invalid attachment status. " +
                $"Expected: {expectedStatus}. Actual: {Status}.");
        }
    }

    private static void ValidateRequiredString(
        string value,
        int maxLength,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(
                $"{parameterName} is required.");
        }

        if (value.Length > maxLength)
        {
            throw new DomainException(
                $"{parameterName} exceeds maximum length of {maxLength}.");
        }
    }
}
