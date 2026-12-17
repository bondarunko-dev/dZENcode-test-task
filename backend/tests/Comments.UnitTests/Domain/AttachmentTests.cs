using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.Domain.Exceptions;

namespace Comments.UnitTests.Domain;

public sealed class AttachmentTests
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime NextAttemptAt =
        UtcNow.AddSeconds(5);

    [Fact]
    public void Create_ValidData_ReturnsAttachment()
    {
        // Arrange
        var comment = CreateComment();

        // Act
        var attachment = Attachment.Create(
            comment,
            "image.png",
            "image/png",
            "originals/image.png",
            1024,
            UtcNow);

        // Assert
        Assert.Equal(0L, attachment.Id);
        Assert.Same(comment, attachment.Comment);
        Assert.Equal(comment.Id, attachment.CommentId);

        Assert.Equal("image.png", attachment.FileName);
        Assert.Equal("image/png", attachment.ContentType);
        Assert.Equal("originals/image.png", attachment.OriginalObjectKey);
        Assert.Equal(1024L, attachment.OriginalSize);

        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(0, attachment.ProcessingAttempts);

        Assert.Equal(UtcNow, attachment.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, attachment.CreatedAt.Kind);

        Assert.Null(attachment.ProcessedObjectKey);
        Assert.Null(attachment.ProcessedSize);
        Assert.Null(attachment.ProcessingStartedAt);
        Assert.Null(attachment.ProcessedAt);
        Assert.Null(attachment.NextAttemptAt);
        Assert.Null(attachment.ErrorMessage);

        Assert.Empty(attachment.RowVersion);
        Assert.Empty(attachment.DomainEvents);
    }

    [Fact]
    public void Create_NullComment_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Attachment.Create(
                null!,
                "image.png",
                "image/png",
                "originals/image.png",
                1024,
                UtcNow));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidFileName_ThrowsDomainException(
        string? fileName)
    {
        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                fileName!,
                "image/png",
                "originals/image.png",
                1024,
                UtcNow));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidContentType_ThrowsDomainException(
        string? contentType)
    {
        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                "image.png",
                contentType!,
                "originals/image.png",
                1024,
                UtcNow));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidObjectKey_ThrowsDomainException(
        string? objectKey)
    {
        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                "image.png",
                "image/png",
                objectKey!,
                1024,
                UtcNow));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void Create_InvalidOriginalSize_ThrowsDomainException(
        long originalSize)
    {
        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                "image.png",
                "image/png",
                "originals/image.png",
                originalSize,
                UtcNow));
    }

    [Fact]
    public void Create_TooLongFileName_ThrowsDomainException()
    {
        var fileName = new string(
            'a',
            Attachment.MaxFileNameLength + 1);

        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                fileName,
                "image/png",
                "originals/image.png",
                1024,
                UtcNow));
    }

    [Fact]
    public void Create_TooLongContentType_ThrowsDomainException()
    {
        var contentType = new string(
            'a',
            Attachment.MaxContentTypeLength + 1);

        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                "image.png",
                contentType,
                "originals/image.png",
                1024,
                UtcNow));
    }

    [Fact]
    public void Create_TooLongObjectKey_ThrowsDomainException()
    {
        var objectKey = new string(
            'a',
            Attachment.MaxObjectKeyLength + 1);

        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                "image.png",
                "image/png",
                objectKey,
                1024,
                UtcNow));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Create_NonUtcDateTime_ThrowsDomainException(
        DateTimeKind kind)
    {
        var invalidTime = DateTime.SpecifyKind(UtcNow, kind);

        Assert.Throws<DomainException>(() =>
            Attachment.Create(
                CreateComment(),
                "image.png",
                "image/png",
                "originals/image.png",
                1024,
                invalidTime));
    }

    [Fact]
    public void StartProcessing_WhenPending_SetsProcessing()
    {
        var attachment = CreateAttachment();

        attachment.StartProcessing(UtcNow);

        Assert.Equal(AttachmentStatus.Processing, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);
        Assert.Equal(UtcNow, attachment.ProcessingStartedAt);
        Assert.Null(attachment.NextAttemptAt);
        Assert.Null(attachment.ErrorMessage);
        Assert.Empty(attachment.DomainEvents);
    }

    [Fact]
    public void StartProcessing_WhenAlreadyProcessing_ThrowsDomainException()
    {
        var attachment = CreateAttachment();

        attachment.StartProcessing(UtcNow);

        Assert.Throws<DomainException>(() =>
            attachment.StartProcessing(UtcNow.AddSeconds(1)));

        Assert.Equal(AttachmentStatus.Processing, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);
        Assert.Equal(UtcNow, attachment.ProcessingStartedAt);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void StartProcessing_NonUtcDateTime_ThrowsDomainException(
        DateTimeKind kind)
    {
        var attachment = CreateAttachment();
        var invalidTime = DateTime.SpecifyKind(UtcNow, kind);

        Assert.Throws<DomainException>(() =>
            attachment.StartProcessing(invalidTime));

        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(0, attachment.ProcessingAttempts);
        Assert.Null(attachment.ProcessingStartedAt);
    }

    [Fact]
    public void Complete_WhenPending_ThrowsDomainException()
    {
        var attachment = CreateAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Complete(
                "processed/image.png",
                512,
                UtcNow));

        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Null(attachment.ProcessedObjectKey);
        Assert.Null(attachment.ProcessedAt);
        Assert.Empty(attachment.DomainEvents);
    }

    [Fact]
    public void Complete_WithoutId_ThrowsDomainException()
    {
        var attachment = CreateProcessingAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Complete(
                "processed/image.png",
                512,
                UtcNow));

        Assert.Equal(AttachmentStatus.Processing, attachment.Status);
        Assert.Null(attachment.ProcessedObjectKey);
        Assert.Null(attachment.ProcessedSize);
        Assert.Null(attachment.ProcessedAt);
        Assert.Empty(attachment.DomainEvents);
    }

    [Fact]
    public void Fail_TransientError_SetsRetryableFailed()
    {
        var attachment = CreateProcessingAttachment();

        attachment.Fail(
            "Temporary error.",
            isPermanent: false,
            utcNow: UtcNow,
            nextAttemptAt: NextAttemptAt);

        Assert.Equal(AttachmentStatus.RetryableFailed, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);
        Assert.Equal("Temporary error.", attachment.ErrorMessage);
        Assert.Equal(NextAttemptAt, attachment.NextAttemptAt);
        Assert.Null(attachment.ProcessingStartedAt);
        Assert.Empty(attachment.DomainEvents);
    }

    [Fact]
    public void Fail_WhenPending_ThrowsDomainException()
    {
        var attachment = CreateAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                "Temporary error.",
                false,
                UtcNow,
                NextAttemptAt));

        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Null(attachment.ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Fail_InvalidErrorMessage_ThrowsDomainException(
        string? errorMessage)
    {
        var attachment = CreateProcessingAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                errorMessage!,
                false,
                UtcNow,
                NextAttemptAt));

        AssertProcessingUnchanged(attachment);
    }

    [Fact]
    public void Fail_TooLongErrorMessage_ThrowsDomainException()
    {
        var attachment = CreateProcessingAttachment();

        var errorMessage = new string(
            'a',
            Attachment.MaxErrorMessageLength + 1);

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                errorMessage,
                false,
                UtcNow,
                NextAttemptAt));

        AssertProcessingUnchanged(attachment);
    }

    [Fact]
    public void Fail_PermanentErrorWithoutId_ThrowsDomainException()
    {
        var attachment = CreateProcessingAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                "Invalid image.",
                true,
                UtcNow));

        AssertProcessingUnchanged(attachment);
    }

    [Fact]
    public void Fail_TransientErrorWithoutNextAttempt_ThrowsDomainException()
    {
        var attachment = CreateProcessingAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                "Temporary error.",
                false,
                UtcNow));

        AssertProcessingUnchanged(attachment);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Fail_NextAttemptNotInFuture_ThrowsDomainException(
        int offsetSeconds)
    {
        var attachment = CreateProcessingAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                "Temporary error.",
                false,
                UtcNow,
                UtcNow.AddSeconds(offsetSeconds)));

        AssertProcessingUnchanged(attachment);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Fail_NonUtcNextAttempt_ThrowsDomainException(
        DateTimeKind kind)
    {
        var attachment = CreateProcessingAttachment();

        var invalidTime = DateTime.SpecifyKind(
            NextAttemptAt,
            kind);

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                "Temporary error.",
                false,
                UtcNow,
                invalidTime));

        AssertProcessingUnchanged(attachment);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Fail_NonUtcCurrentTime_ThrowsDomainException(
        DateTimeKind kind)
    {
        var attachment = CreateProcessingAttachment();
        var invalidTime = DateTime.SpecifyKind(UtcNow, kind);

        Assert.Throws<DomainException>(() =>
            attachment.Fail(
                "Temporary error.",
                false,
                invalidTime,
                NextAttemptAt));

        AssertProcessingUnchanged(attachment);
    }

    [Fact]
    public void Retry_WhenNextAttemptTimeReached_SetsPending()
    {
        var attachment = CreateRetryableFailedAttachment();

        attachment.Retry(NextAttemptAt);

        AssertPendingAfterReset(attachment);
    }

    [Fact]
    public void Retry_WhenNextAttemptTimePassed_SetsPending()
    {
        var attachment = CreateRetryableFailedAttachment();

        attachment.Retry(NextAttemptAt.AddSeconds(1));

        AssertPendingAfterReset(attachment);
    }

    [Fact]
    public void Retry_BeforeNextAttemptTime_ThrowsDomainException()
    {
        var attachment = CreateRetryableFailedAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Retry(NextAttemptAt.AddTicks(-1)));

        Assert.Equal(AttachmentStatus.RetryableFailed, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);
        Assert.Equal(NextAttemptAt, attachment.NextAttemptAt);
        Assert.Equal("Temporary error.", attachment.ErrorMessage);
        Assert.Empty(attachment.DomainEvents);
    }

    [Fact]
    public void Retry_WhenPending_ThrowsDomainException()
    {
        var attachment = CreateAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Retry(UtcNow));

        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(0, attachment.ProcessingAttempts);
    }

    [Fact]
    public void Retry_WhenProcessing_ThrowsDomainException()
    {
        var attachment = CreateProcessingAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.Retry(UtcNow));

        AssertProcessingUnchanged(attachment);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Retry_NonUtcDateTime_ThrowsDomainException(
        DateTimeKind kind)
    {
        var attachment = CreateRetryableFailedAttachment();

        var invalidTime = DateTime.SpecifyKind(
            NextAttemptAt,
            kind);

        Assert.Throws<DomainException>(() =>
            attachment.Retry(invalidTime));

        Assert.Equal(AttachmentStatus.RetryableFailed, attachment.Status);
        Assert.Equal(NextAttemptAt, attachment.NextAttemptAt);
        Assert.Equal(1, attachment.ProcessingAttempts);
    }

    [Fact]
    public void StartProcessing_AfterRetry_IncrementsAttempts()
    {
        var attachment = CreateRetryableFailedAttachment();

        attachment.Retry(NextAttemptAt);
        attachment.StartProcessing(NextAttemptAt);

        Assert.Equal(AttachmentStatus.Processing, attachment.Status);
        Assert.Equal(2, attachment.ProcessingAttempts);
        Assert.Equal(NextAttemptAt, attachment.ProcessingStartedAt);
        Assert.Null(attachment.NextAttemptAt);
        Assert.Null(attachment.ErrorMessage);
    }

    [Fact]
    public void StartProcessing_WhenRetryableFailed_ThrowsDomainException()
    {
        var attachment = CreateRetryableFailedAttachment();

        Assert.Throws<DomainException>(() =>
            attachment.StartProcessing(NextAttemptAt));

        Assert.Equal(AttachmentStatus.RetryableFailed, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);
        Assert.Equal(NextAttemptAt, attachment.NextAttemptAt);
    }

    [Fact]
    public void RecoverProcessing_WhenProcessing_SetsPending()
    {
        var attachment = CreateProcessingAttachment();

        attachment.RecoverProcessing();

        AssertPendingAfterReset(attachment);
    }

    [Fact]
    public void RecoverProcessing_WhenPending_ThrowsDomainException()
    {
        var attachment = CreateAttachment();

        Assert.Throws<DomainException>(
            attachment.RecoverProcessing);

        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(0, attachment.ProcessingAttempts);
    }

    [Fact]
    public void RecoverProcessing_WhenRetryableFailed_ThrowsDomainException()
    {
        var attachment = CreateRetryableFailedAttachment();

        Assert.Throws<DomainException>(
            attachment.RecoverProcessing);

        Assert.Equal(AttachmentStatus.RetryableFailed, attachment.Status);
        Assert.Equal(NextAttemptAt, attachment.NextAttemptAt);
        Assert.Equal(1, attachment.ProcessingAttempts);
    }

    [Fact]
    public void StartProcessing_AfterRecovery_IncrementsAttempts()
    {
        var attachment = CreateProcessingAttachment();

        attachment.RecoverProcessing();
        attachment.StartProcessing(UtcNow.AddMinutes(1));

        Assert.Equal(AttachmentStatus.Processing, attachment.Status);
        Assert.Equal(2, attachment.ProcessingAttempts);
        Assert.Equal(
            UtcNow.AddMinutes(1),
            attachment.ProcessingStartedAt);
    }

    [Fact]
    public void RegisterUploaded_WithoutId_ThrowsDomainException()
    {
        var attachment = CreateAttachment();

        Assert.Throws<DomainException>(
            attachment.RegisterUploaded);

        Assert.Empty(attachment.DomainEvents);
    }

    private static Comment CreateComment()
    {
        return Comment.Create(
            "Developer",
            "developer@example.com",
            null,
            "Test comment.",
            UtcNow);
    }

    private static Attachment CreateAttachment()
    {
        return Attachment.Create(
            CreateComment(),
            "image.png",
            "image/png",
            "originals/image.png",
            1024,
            UtcNow);
    }

    private static Attachment CreateProcessingAttachment()
    {
        var attachment = CreateAttachment();

        attachment.StartProcessing(UtcNow);

        return attachment;
    }

    private static Attachment CreateRetryableFailedAttachment()
    {
        var attachment = CreateProcessingAttachment();

        attachment.Fail(
            "Temporary error.",
            false,
            UtcNow,
            NextAttemptAt);

        return attachment;
    }

    private static void AssertProcessingUnchanged(
        Attachment attachment)
    {
        Assert.Equal(AttachmentStatus.Processing, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);
        Assert.Equal(UtcNow, attachment.ProcessingStartedAt);

        Assert.Null(attachment.NextAttemptAt);
        Assert.Null(attachment.ErrorMessage);
        Assert.Null(attachment.ProcessedAt);
        Assert.Null(attachment.ProcessedObjectKey);
        Assert.Null(attachment.ProcessedSize);

        Assert.Empty(attachment.DomainEvents);
    }

    private static void AssertPendingAfterReset(
        Attachment attachment)
    {
        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(1, attachment.ProcessingAttempts);

        Assert.Null(attachment.ProcessingStartedAt);
        Assert.Null(attachment.NextAttemptAt);
        Assert.Null(attachment.ErrorMessage);
        Assert.Null(attachment.ProcessedAt);
        Assert.Null(attachment.ProcessedObjectKey);
        Assert.Null(attachment.ProcessedSize);

        Assert.Empty(attachment.DomainEvents);
    }
}
