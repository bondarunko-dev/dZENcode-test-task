namespace Comments.Infrastructure.Persistence.Outbox;

public static class OutboxProcessingPolicy
{
    public static readonly TimeSpan PollingInterval =
        TimeSpan.FromSeconds(1);

    public static readonly TimeSpan ErrorDelay =
        TimeSpan.FromSeconds(5);

    public static TimeSpan GetRetryDelay(int previousRetryCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            previousRetryCount);

        var exponent = Math.Min(previousRetryCount, 5);

        var delaySeconds = Math.Min(
            60,
            2 * (1 << exponent));

        return TimeSpan.FromSeconds(delaySeconds);
    }
}
