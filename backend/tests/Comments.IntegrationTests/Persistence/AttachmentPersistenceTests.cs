using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class AttachmentPersistenceTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Attachment_ShouldBePersisted()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var attachment = await context.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.True(attachment.Id > 0);
        Assert.True(attachment.CommentId > 0);
        Assert.Equal("image.png", attachment.FileName);
        Assert.Equal("image/png", attachment.ContentType);
        Assert.Equal("original/image.png", attachment.OriginalObjectKey);
        Assert.Equal(2048L, attachment.OriginalSize);
        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(0, attachment.ProcessingAttempts);
        Assert.Equal(UtcNow, attachment.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, attachment.CreatedAt.Kind);

        Assert.Null(attachment.ProcessedObjectKey);
        Assert.Null(attachment.ProcessedSize);
        Assert.Null(attachment.ProcessedAt);
        Assert.Null(attachment.ProcessingStartedAt);
        Assert.Null(attachment.NextAttemptAt);
        Assert.Null(attachment.ErrorMessage);

        Assert.Equal(8, attachment.RowVersion.Length);
    }

    [Fact]
    public async Task Comment_ShouldLoadAttachment()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var comment = await context.Comments
            .AsNoTracking()
            .Include(x => x.Attachment)
            .SingleAsync();

        Assert.NotNull(comment.Attachment);
        Assert.Equal(attachmentId, comment.Attachment.Id);
        Assert.Equal(comment.Id, comment.Attachment.CommentId);
    }

    [Fact]
    public async Task Attachment_ShouldLoadComment()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var attachment = await context.Attachments
            .AsNoTracking()
            .Include(x => x.Comment)
            .SingleAsync(x => x.Id == attachmentId);

        Assert.NotNull(attachment.Comment);
        Assert.Equal(attachment.CommentId, attachment.Comment.Id);
        Assert.Equal("TestUser", attachment.Comment.UserName);
    }

    [Fact]
    public async Task Attachment_ProcessingState_ShouldBePersisted()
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

        Assert.Equal(AttachmentStatus.Processing, persisted.Status);
        Assert.Equal(1, persisted.ProcessingAttempts);
        Assert.Equal(startedAt, persisted.ProcessingStartedAt);
        Assert.Null(persisted.NextAttemptAt);
        Assert.Null(persisted.ErrorMessage);
    }

    [Fact]
    public async Task Attachment_ReadyState_ShouldBePersisted()
    {
        var attachmentId = await CreateAttachmentAsync();
        var processedAt = UtcNow.AddSeconds(2);

        await using (var context = CreateDbContext())
        {
            var attachment = await context.Attachments
                .SingleAsync(x => x.Id == attachmentId);

            attachment.StartProcessing(UtcNow.AddSeconds(1));

            await context.SaveChangesAsync();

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

        Assert.Equal(AttachmentStatus.Ready, persisted.Status);
        Assert.Equal("processed/image.png", persisted.ProcessedObjectKey);
        Assert.Equal(1024L, persisted.ProcessedSize);
        Assert.Equal(processedAt, persisted.ProcessedAt);
        Assert.Equal(1, persisted.ProcessingAttempts);

        Assert.Null(persisted.ProcessingStartedAt);
        Assert.Null(persisted.NextAttemptAt);
        Assert.Null(persisted.ErrorMessage);
    }

    [Fact]
    public async Task Attachment_RetryableFailure_ShouldBePersisted()
    {
        var attachmentId = await CreateAttachmentAsync();
        var failedAt = UtcNow.AddSeconds(2);
        var nextAttemptAt = failedAt.AddSeconds(5);

        await using (var context = CreateDbContext())
        {
            var attachment = await context.Attachments
                .SingleAsync(x => x.Id == attachmentId);

            attachment.StartProcessing(UtcNow.AddSeconds(1));

            await context.SaveChangesAsync();

            attachment.Fail(
                "Temporary storage error",
                false,
                failedAt,
                nextAttemptAt);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(AttachmentStatus.RetryableFailed, persisted.Status);
        Assert.Equal("Temporary storage error", persisted.ErrorMessage);
        Assert.Equal(nextAttemptAt, persisted.NextAttemptAt);
        Assert.Equal(1, persisted.ProcessingAttempts);

        Assert.Null(persisted.ProcessingStartedAt);
        Assert.Null(persisted.ProcessedAt);
    }

    [Fact]
    public async Task Attachment_PermanentFailure_ShouldBePersisted()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using (var context = CreateDbContext())
        {
            var attachment = await context.Attachments
                .SingleAsync(x => x.Id == attachmentId);

            attachment.StartProcessing(UtcNow.AddSeconds(1));

            await context.SaveChangesAsync();

            attachment.Fail(
                "Invalid image format",
                true,
                UtcNow.AddSeconds(2));

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(AttachmentStatus.Failed, persisted.Status);
        Assert.Equal("Invalid image format", persisted.ErrorMessage);
        Assert.Equal(1, persisted.ProcessingAttempts);

        Assert.Null(persisted.NextAttemptAt);
        Assert.Null(persisted.ProcessingStartedAt);
        Assert.Null(persisted.ProcessedAt);
    }

    [Fact]
    public async Task Comment_ShouldNotHaveMultipleAttachments()
    {
        await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var comment = await context.Comments.SingleAsync();

        var secondAttachment = Attachment.Create(
            comment,
            "second.png",
            "image/png",
            "original/second.png",
            1024L,
            UtcNow);

        context.Attachments.Add(secondAttachment);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());

        await using var readContext = CreateDbContext();

        Assert.Equal(
            1,
            await readContext.Attachments.CountAsync());
    }

    [Fact]
    public async Task ResetDatabase_ShouldRemoveRelatedEntities()
    {
        await CreateAttachmentAsync();

        await using (var context = CreateDbContext())
        {
            Assert.Equal(1, await context.Comments.CountAsync());
            Assert.Equal(1, await context.Attachments.CountAsync());
        }

        await Fixture.ResetDatabaseAsync();

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.Comments.AnyAsync());
        Assert.False(await readContext.Attachments.AnyAsync());
    }

    private async Task<long> CreateAttachmentAsync()
    {
        await using var context = CreateDbContext();

        var comment = Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Comment with attachment",
            UtcNow);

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
