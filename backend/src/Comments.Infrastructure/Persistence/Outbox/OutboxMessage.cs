namespace Comments.Infrastructure.Persistence.Outbox;

public sealed class OutboxMessage
{
    public const int MaxTypeLength = 255;
    public const int MaxErrorMessageLength = 2000;

    public Guid Id { get; private set; }

    public long SequenceNumber { get; private set; }

    public string Type { get; private set; } = null!;

    public string Payload { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public int RetryCount { get; private set; }

    public DateTime NextAttemptAt { get; private set; }

    public string? ErrorMessage { get; private set; }

    public DateTime? FailedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    private OutboxMessage()
    {
    }

    public static OutboxMessage Create(
        Guid id,
        string type,
        string payload,
        DateTime utcNow)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Message ID cannot be empty.",
                nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);

        if (type.Length > MaxTypeLength)
        {
            throw new ArgumentException(
                "Message type is too long.",
                nameof(type));
        }

        EnsureUtc(utcNow);

        return new OutboxMessage
        {
            Id = id,
            Type = type,
            Payload = payload,
            CreatedAt = utcNow,
            NextAttemptAt = utcNow,
            RetryCount = 0
        };
    }

    public void MarkProcessed(DateTime utcNow)
    {
        EnsurePending();
        EnsureUtc(utcNow);

        ProcessedAt = utcNow;
        ErrorMessage = null;
    }

    public void RegisterFailure(
        string errorMessage,
        DateTime utcNow,
        DateTime? nextAttemptAt)
    {
        EnsurePending();
        EnsureUtc(utcNow);

        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        if (nextAttemptAt.HasValue)
        {
            EnsureUtc(nextAttemptAt.Value);

            if (nextAttemptAt.Value <= utcNow)
            {
                throw new ArgumentException(
                    "Next attempt must be in the future.",
                    nameof(nextAttemptAt));
            }
        }

        RetryCount = checked(RetryCount + 1);

        ErrorMessage = errorMessage.Length > MaxErrorMessageLength
            ? errorMessage[..MaxErrorMessageLength]
            : errorMessage;

        if (nextAttemptAt.HasValue)
        {
            NextAttemptAt = nextAttemptAt.Value;
        }
        else
        {
            FailedAt = utcNow;
        }
    }

    private void EnsurePending()
    {
        if (ProcessedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Message has already been processed.");
        }

        if (FailedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Message has permanently failed.");
        }
    }

    private static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Date and time must be UTC.",
                nameof(value));
        }
    }
}
