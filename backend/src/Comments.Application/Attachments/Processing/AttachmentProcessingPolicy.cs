namespace Comments.Application.Attachments.Processing;

public static class AttachmentProcessingPolicy
{
    public const int MaxAttempts = 5;

    public static TimeSpan LeaseDuration { get; } =
        TimeSpan.FromMinutes(5);

    public static TimeSpan PollingInterval { get; } =
        TimeSpan.FromSeconds(2);

    public static TimeSpan ErrorDelay { get; } =
        TimeSpan.FromSeconds(5);

    public static TimeSpan GetRetryDelay(int processingAttempts)
    {
        if (processingAttempts < 1 ||
            processingAttempts >= MaxAttempts)
        {
            throw new ArgumentOutOfRangeException(
                nameof(processingAttempts));
        }

        return TimeSpan.FromSeconds(
            5 * (1 << (processingAttempts - 1)));
    }
}
