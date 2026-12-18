using Comments.Application.Attachments.Processing;

namespace Comments.UnitTests.Application.Attachments;

public sealed class AttachmentProcessingPolicyTests
{
    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(4, 40)]
    public void GetRetryDelay_ReturnsExponentialDelay(
        int attempt,
        int expectedSeconds)
    {
        var result =
            AttachmentProcessingPolicy.GetRetryDelay(attempt);

        Assert.Equal(
            TimeSpan.FromSeconds(expectedSeconds),
            result);
    }

    [Fact]
    public void MaxAttempts_IsFive()
    {
        Assert.Equal(
            5,
            AttachmentProcessingPolicy.MaxAttempts);
    }

    [Fact]
    public void LeaseDuration_IsFiveMinutes()
    {
        Assert.Equal(
            TimeSpan.FromMinutes(5),
            AttachmentProcessingPolicy.LeaseDuration);
    }

    [Fact]
    public void PollingInterval_IsTwoSeconds()
    {
        Assert.Equal(
            TimeSpan.FromSeconds(2),
            AttachmentProcessingPolicy.PollingInterval);
    }

    [Fact]
    public void ErrorDelay_IsFiveSeconds()
    {
        Assert.Equal(
            TimeSpan.FromSeconds(5),
            AttachmentProcessingPolicy.ErrorDelay);
    }
}
