using Comments.Domain.Entities;
using Comments.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class UtcDateTimeTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new DateTime(
            2026, 12, 16, 10, 0, 0,
            DateTimeKind.Utc)
        .AddTicks(1234567);

    [Fact]
    public async Task Comment_CreatedAt_ShouldPreserveUtc()
    {
        long commentId;

        await using (var context = CreateDbContext())
        {
            var comment = CreateComment();

            context.Comments.Add(comment);

            await context.SaveChangesAsync();

            commentId = comment.Id;
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Comments
            .AsNoTracking()
            .SingleAsync(x => x.Id == commentId);

        AssertUtcDateTime(UtcNow, persisted.CreatedAt);
    }

    [Fact]
    public async Task Attachment_ProcessingStartedAt_ShouldPreserveUtc()
    {
        var attachmentId = await CreateAttachmentAsync();
        var startedAt = UtcNow.AddSeconds(1);

        await using (var context = CreateDbContext())
        {
            var attachment = await context.Attachments
                .SingleAsync(x => x.Id == attachmentId);

            attachment.StartProcessing(startedAt);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        AssertUtcDateTime(
            startedAt,
            persisted.ProcessingStartedAt);
    }

    [Fact]
    public async Task Attachment_ProcessedAt_ShouldPreserveUtc()
    {
        var attachmentId = await CreateAttachmentAsync();
        var processedAt = UtcNow.AddSeconds(2);

        await using (var context = CreateDbContext())
        {
            var attachment = await context.Attachments
                .SingleAsync(x => x.Id == attachmentId);

            attachment.StartProcessing(UtcNow.AddSeconds(1));

            attachment.Complete(
                "processed/image.png",
                1024L,
                processedAt);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        AssertUtcDateTime(
            processedAt,
            persisted.ProcessedAt);
    }

    [Fact]
    public async Task Attachment_NextAttemptAt_ShouldPreserveUtc()
    {
        var attachmentId = await CreateAttachmentAsync();
        var failedAt = UtcNow.AddSeconds(2);
        var nextAttemptAt = failedAt.AddSeconds(5);

        await using (var context = CreateDbContext())
        {
            var attachment = await context.Attachments
                .SingleAsync(x => x.Id == attachmentId);

            attachment.StartProcessing(UtcNow.AddSeconds(1));

            attachment.Fail(
                "Temporary error",
                false,
                failedAt,
                nextAttemptAt);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        AssertUtcDateTime(
            nextAttemptAt,
            persisted.NextAttemptAt);
    }

    [Fact]
    public async Task Attachment_NullableDates_ShouldRemainNull()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var persisted = await context.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Null(persisted.ProcessingStartedAt);
        Assert.Null(persisted.ProcessedAt);
        Assert.Null(persisted.NextAttemptAt);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task NonUtcDateTime_ShouldBeRejected(
        DateTimeKind kind)
    {
        long commentId;

        await using (var context = CreateDbContext())
        {
            var comment = CreateComment();

            context.Comments.Add(comment);

            await context.SaveChangesAsync();

            commentId = comment.Id;

            var invalidDateTime =
                DateTime.SpecifyKind(
                    UtcNow.AddSeconds(1),
                    kind);

            context.Entry(comment)
                .Property(x => x.CreatedAt)
                .CurrentValue = invalidDateTime;

            var exception = await Record.ExceptionAsync(
                () => context.SaveChangesAsync());

            Assert.NotNull(exception);

            var rootException = exception.GetBaseException();

            Assert.IsType<InvalidOperationException>(
                rootException);
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Comments
            .AsNoTracking()
            .SingleAsync(x => x.Id == commentId);

        AssertUtcDateTime(UtcNow, persisted.CreatedAt);
    }

    private static void AssertUtcDateTime(
        DateTime expected,
        DateTime? actual)
    {
        Assert.NotNull(actual);

        Assert.Equal(
            expected.Ticks,
            actual.Value.Ticks);

        Assert.Equal(
            DateTimeKind.Utc,
            actual.Value.Kind);
    }

    private static Comment CreateComment()
    {
        return Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "UTC integration test",
            UtcNow);
    }

    private async Task<long> CreateAttachmentAsync()
    {
        await using var context = CreateDbContext();

        var comment = CreateComment();

        context.Comments.Add(comment);

        await context.SaveChangesAsync();

        var attachment = Attachment.Create(
            comment,
            "image.png",
            "image/png",
            "original/image.png",
            2048L,
            UtcNow);

        context.Attachments.Add(attachment);

        await context.SaveChangesAsync();

        return attachment.Id;
    }
}
