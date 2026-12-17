using System.Text.Json;
using Comments.Domain.Entities;
using Comments.Infrastructure.Persistence.Outbox;
using Comments.IntegrationTests.Fixtures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class TransactionTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Transaction_ShouldCommitCommentAndOutbox()
    {
        long commentId;
        Guid messageId;

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            var comment = CreateComment();

            context.Comments.Add(comment);

            await context.SaveChangesAsync();

            commentId = comment.Id;

            comment.RegisterCreated();

            var domainEvent = Assert.Single(comment.DomainEvents);

            var message = OutboxMessage.Create(
                domainEvent.EventId,
                "CommentCreated.v1",
                JsonSerializer.Serialize(new { commentId }),
                domainEvent.OccurredAt);

            context.OutboxMessages.Add(message);

            await context.SaveChangesAsync();

            messageId = message.Id;

            await transaction.CommitAsync();

            comment.ClearDomainEvents();
        }

        await using var readContext = CreateDbContext();

        Assert.True(
            await readContext.Comments
                .AnyAsync(x => x.Id == commentId));

        var persistedMessage = await readContext.OutboxMessages
            .SingleAsync(x => x.Id == messageId);

        using var payload =
            JsonDocument.Parse(persistedMessage.Payload);

        Assert.Equal(
            commentId,
            payload.RootElement
                .GetProperty("commentId")
                .GetInt64());
    }

    [Fact]
    public async Task Transaction_ShouldCommitCommentAttachmentAndOutbox()
    {
        long commentId;
        long attachmentId;

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            var comment = CreateComment();

            var attachment = CreateAttachment(comment);

            context.Comments.Add(comment);
            context.Attachments.Add(attachment);

            await context.SaveChangesAsync();

            commentId = comment.Id;
            attachmentId = attachment.Id;

            comment.RegisterCreated();
            attachment.RegisterUploaded();

            var commentEvent =
                Assert.Single(comment.DomainEvents);

            var attachmentEvent =
                Assert.Single(attachment.DomainEvents);

            context.OutboxMessages.AddRange(
                OutboxMessage.Create(
                    commentEvent.EventId,
                    "CommentCreated.v1",
                    JsonSerializer.Serialize(new
                    {
                        commentId
                    }),
                    commentEvent.OccurredAt),
                OutboxMessage.Create(
                    attachmentEvent.EventId,
                    "AttachmentUploaded.v1",
                    JsonSerializer.Serialize(new
                    {
                        attachmentId,
                        commentId
                    }),
                    attachmentEvent.OccurredAt));

            await context.SaveChangesAsync();

            await transaction.CommitAsync();

            comment.ClearDomainEvents();
            attachment.ClearDomainEvents();
        }

        await using var readContext = CreateDbContext();

        var persistedComment = await readContext.Comments
            .AsNoTracking()
            .Include(x => x.Attachment)
            .SingleAsync(x => x.Id == commentId);

        Assert.NotNull(persistedComment.Attachment);

        Assert.Equal(
            attachmentId,
            persistedComment.Attachment.Id);

        Assert.Equal(
            commentId,
            persistedComment.Attachment.CommentId);

        var messages = await readContext.OutboxMessages
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal(2, messages.Count);

        Assert.Contains(
            messages,
            x => x.Type == "CommentCreated.v1");

        Assert.Contains(
            messages,
            x => x.Type == "AttachmentUploaded.v1");
    }

    [Fact]
    public async Task Transaction_ShouldRollbackAllEntities()
    {
        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            var comment = CreateComment();
            var attachment = CreateAttachment(comment);

            context.Comments.Add(comment);
            context.Attachments.Add(attachment);

            await context.SaveChangesAsync();

            context.OutboxMessages.Add(
                CreateOutboxMessage(comment.Id));

            await context.SaveChangesAsync();

            Assert.Equal(
                1,
                await context.Comments.CountAsync());

            Assert.Equal(
                1,
                await context.Attachments.CountAsync());

            Assert.Equal(
                1,
                await context.OutboxMessages.CountAsync());

            await transaction.RollbackAsync();
        }

        await AssertDatabaseIsEmptyAsync();
    }

    [Fact]
    public async Task Transaction_ShouldRollbackWhenOutboxInsertFails()
    {
        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            var comment = CreateComment();
            var attachment = CreateAttachment(comment);

            context.Comments.Add(comment);
            context.Attachments.Add(attachment);

            await context.SaveChangesAsync();

            Assert.True(comment.Id > 0);
            Assert.True(attachment.Id > 0);

            context.OutboxMessages.Add(
                OutboxMessage.Create(
                    Guid.NewGuid(),
                    "CommentCreated.v1",
                    "invalid-json",
                    UtcNow));

            var exception =
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => context.SaveChangesAsync());

            var sqlException = Assert.IsType<SqlException>(
                exception.GetBaseException());

            Assert.Equal(547, sqlException.Number);

            Assert.Contains(
                "CK_OutboxMessages_Payload",
                sqlException.Message);

            await transaction.RollbackAsync();
        }

        await AssertDatabaseIsEmptyAsync();
    }

    [Fact]
    public async Task Transaction_ShouldRollbackWhenDisposed()
    {
        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            var comment = CreateComment();

            context.Comments.Add(comment);

            await context.SaveChangesAsync();

            context.OutboxMessages.Add(
                CreateOutboxMessage(comment.Id));

            await context.SaveChangesAsync();

            // Intentionally no CommitAsync or RollbackAsync.
        }

        await AssertDatabaseIsEmptyAsync();
    }

    [Fact]
    public async Task Transaction_UncommittedData_ShouldNotBeVisible()
    {
        await using var writeContext = CreateDbContext();

        await using var transaction =
            await writeContext.Database.BeginTransactionAsync();

        var comment = CreateComment();

        writeContext.Comments.Add(comment);

        await writeContext.SaveChangesAsync();

        writeContext.OutboxMessages.Add(
            CreateOutboxMessage(comment.Id));

        await writeContext.SaveChangesAsync();

        await using var readContext = CreateDbContext();

        Assert.False(
            await readContext.Comments
                .AnyAsync(x => x.Id == comment.Id));

        Assert.False(
            await readContext.OutboxMessages.AnyAsync());

        await transaction.CommitAsync();

        Assert.True(
            await readContext.Comments
                .AnyAsync(x => x.Id == comment.Id));

        Assert.True(
            await readContext.OutboxMessages.AnyAsync());
    }

    private static Comment CreateComment()
    {
        return Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Transaction integration test",
            UtcNow);
    }

    private static Attachment CreateAttachment(
        Comment comment)
    {
        return Attachment.Create(
            comment,
            "image.png",
            "image/png",
            "original/image.png",
            2048L,
            UtcNow);
    }

    private static OutboxMessage CreateOutboxMessage(
        long commentId)
    {
        return OutboxMessage.Create(
            Guid.NewGuid(),
            "CommentCreated.v1",
            JsonSerializer.Serialize(new { commentId }),
            UtcNow);
    }

    private async Task AssertDatabaseIsEmptyAsync()
    {
        await using var context = CreateDbContext();

        Assert.False(await context.Comments.AnyAsync());
        Assert.False(await context.Attachments.AnyAsync());
        Assert.False(await context.OutboxMessages.AnyAsync());
    }
}
