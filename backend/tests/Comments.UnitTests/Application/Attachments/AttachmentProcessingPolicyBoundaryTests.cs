using Comments.Application.Attachments.Processing;

namespace Comments.UnitTests.Application.Attachments;

public sealed class AttachmentProcessingPolicyBoundaryTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(6)]
    public void GetRetryDelay_InvalidAttempt_Throws(
        int attempt)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AttachmentProcessingPolicy.GetRetryDelay(attempt));
    }
}
