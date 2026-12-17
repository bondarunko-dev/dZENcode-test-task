using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.Infrastructure.Persistence.Outbox;
using Comments.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class ConcurrencyTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Attachment_RowVersion_ShouldBeGenerated()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var attachment = await context.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(8, attachment.RowVersion.Length);

        Assert.Contains(
            attachment.RowVersion,
            value => value != 0);
    }

    [Fact]
    public async Task Attachment_RowVersion_ShouldChangeAfterUpdate()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var context = CreateDbContext();

        var attachment = await context.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        var originalVersion = attachment.RowVersion.ToArray();

        attachment.StartProcessing(UtcNow.AddSeconds(1));

        await context.SaveChangesAsync();

        Assert.False(
            originalVersion.SequenceEqual(
                attachment.RowVersion));

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(
            attachment.RowVersion,
            persisted.RowVersion);
    }

    [Fact]
    public async Task ConcurrentUpdate_ShouldThrowConcurrencyException()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var firstAttachment = await firstContext.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        var secondAttachment = await secondContext.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(
            firstAttachment.RowVersion,
            secondAttachment.RowVersion);

        firstAttachment.StartProcessing(UtcNow.AddSeconds(1));

        secondAttachment.StartProcessing(UtcNow.AddSeconds(2));

        await firstContext.SaveChangesAsync();

        var exception =
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
                () => secondContext.SaveChangesAsync());

        Assert.Single(exception.Entries);

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(
            AttachmentStatus.Processing,
            persisted.Status);

        Assert.Equal(1, persisted.ProcessingAttempts);

        Assert.Equal(
            UtcNow.AddSeconds(1),
            persisted.ProcessingStartedAt);
    }

    [Fact]
    public async Task ConcurrentDelete_ShouldThrowConcurrencyException()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var firstAttachment = await firstContext.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        var secondAttachment = await secondContext.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        firstAttachment.StartProcessing(UtcNow.AddSeconds(1));

        await firstContext.SaveChangesAsync();

        secondContext.Attachments.Remove(secondAttachment);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => secondContext.SaveChangesAsync());

        await using var readContext = CreateDbContext();

        Assert.True(
            await readContext.Attachments
                .AnyAsync(x => x.Id == attachmentId));
    }

    [Fact]
    public async Task ConcurrentUpdate_ShouldSucceedAfterReload()
    {
        var attachmentId = await CreateAttachmentAsync();

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var firstAttachment = await firstContext.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        var secondAttachment = await secondContext.Attachments
            .SingleAsync(x => x.Id == attachmentId);

        firstAttachment.StartProcessing(UtcNow.AddSeconds(1));

        secondAttachment.StartProcessing(UtcNow.AddSeconds(2));

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => secondContext.SaveChangesAsync());

        await secondContext.Entry(secondAttachment)
            .ReloadAsync();

        Assert.Equal(
            AttachmentStatus.Processing,
            secondAttachment.Status);

        Assert.Equal(
            firstAttachment.RowVersion,
            secondAttachment.RowVersion);

        secondAttachment.Complete(
            "processed/image.png",
            1024L,
            UtcNow.AddSeconds(3));

        await secondContext.SaveChangesAsync();

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync(x => x.Id == attachmentId);

        Assert.Equal(
            AttachmentStatus.Ready,
            persisted.Status);

        Assert.Equal(1, persisted.ProcessingAttempts);
        Assert.Equal(1024L, persisted.ProcessedSize);
    }

    [Fact]
    public async Task OutboxMessage_ShouldDetectConcurrentUpdate()
    {
        var messageId = Guid.NewGuid();

        await using (var context = CreateDbContext())
        {
            var message = OutboxMessage.Create(
                messageId,
                "CommentCreated.v1",
                "{}",
                UtcNow);

            context.OutboxMessages.Add(message);

            await context.SaveChangesAsync();
        }

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var firstMessage = await firstContext.OutboxMessages
            .SingleAsync(x => x.Id == messageId);

        var secondMessage = await secondContext.OutboxMessages
            .SingleAsync(x => x.Id == messageId);

        firstMessage.MarkProcessed(UtcNow.AddSeconds(1));

        secondMessage.MarkProcessed(UtcNow.AddSeconds(2));

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => secondContext.SaveChangesAsync());

        await using var readContext = CreateDbContext();

        var persisted = await readContext.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.Id == messageId);

        Assert.Equal(
            UtcNow.AddSeconds(1),
            persisted.ProcessedAt);
    }

    private async Task<long> CreateAttachmentAsync()
    {
        await using var context = CreateDbContext();

        var comment = Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Concurrency integration test",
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
