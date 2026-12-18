namespace Comments.IntegrationTests.TestDoubles;

internal sealed class ManualTimeProvider(
    DateTimeOffset initialTime) : TimeProvider
{
    private DateTimeOffset _currentTime = initialTime;

    public override DateTimeOffset GetUtcNow()
    {
        return _currentTime;
    }

    public void Advance(TimeSpan duration)
    {
        _currentTime += duration;
    }
}
