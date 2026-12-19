namespace Comments.Infrastructure.Persistence.Outbox;

public enum OutboxProcessingResult
{
    NoMessage,
    Published,
    RetryScheduled,
    PermanentlyFailed,
    ConcurrencyConflict
}
