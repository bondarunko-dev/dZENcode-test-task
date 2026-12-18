using System.Text;
using Comments.Application.Abstractions.Messaging;
using Comments.Application.Attachments.Models;
using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.IntegrationEvents;
using Comments.Infrastructure.Attachments.Validation;
using Comments.Infrastructure.Persistence;
using Comments.Infrastructure.Persistence.Outbox;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Fixtures;
using Comments.IntegrationTests.TestDoubles;
using Comments.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Comments.IntegrationTests.Application;

public sealed class CreateCommentWithAttachmentHandlerTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_PersistsCommentAttachmentAndOutbox()
    {
        var storage = new InMemoryFileStorage();

        await using var context = CreateDbContext();

        var handler = CreateHandler(context, storage);

        using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes("Test attachment"));

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            stream.Length,
            stream);

        var validated = await new AttachmentValidator()
            .ValidateContentAsync(upload);

        var result = await handler.HandleAsync(
            CreateCommand(),
            upload,
            validated);

        await using var readContext = CreateDbContext();

        var comment = await readContext.Comments.SingleAsync();
        var attachment = await readContext.Attachments.SingleAsync();

        Assert.Equal(comment.Id, result.Id);
        Assert.Equal(comment.Id, attachment.CommentId);
        Assert.Equal(AttachmentStatus.Pending, attachment.Status);
        Assert.Equal(0, attachment.ProcessingAttempts);

        Assert.NotNull(result.Attachment);
        Assert.Equal(attachment.Id, result.Attachment.Id);

        Assert.Single(storage.Keys);
        Assert.Contains(attachment.OriginalObjectKey, storage.Keys);

        var eventTypes = await readContext.OutboxMessages
            .Select(message => message.Type)
            .ToListAsync();

        Assert.Equal(2, eventTypes.Count);
        Assert.Contains("CommentCreated.v1", eventTypes);
        Assert.Contains("AttachmentUploaded.v1", eventTypes);
    }

    [Fact]
    public async Task HandleAsync_OutboxFailure_RollsBackAndDeletesOriginal()
    {
        var storage = new InMemoryFileStorage();

        await using (var context = CreateDbContext())
        {
            var handler = CreateHandler(
                context,
                storage,
                new InvalidPayloadOutboxWriter(context));

            using var stream = new MemoryStream(
                Encoding.UTF8.GetBytes("Test attachment"));

            var upload = new AttachmentUpload(
                "document.txt",
                "text/plain",
                stream.Length,
                stream);

            var validated = await new AttachmentValidator()
                .ValidateContentAsync(upload);

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                handler.HandleAsync(
                    CreateCommand(),
                    upload,
                    validated));
        }

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.Comments.AnyAsync());
        Assert.False(await readContext.Attachments.AnyAsync());
        Assert.False(await readContext.OutboxMessages.AnyAsync());
        Assert.Empty(storage.Keys);
    }

    [Fact]
    public async Task HandleAsync_StorageFailure_DoesNotCreateDatabaseRecords()
    {
        var storage = new InMemoryFileStorage
        {
            UploadFailure = new IOException("Storage unavailable.")
        };

        await using var context = CreateDbContext();

        var handler = CreateHandler(context, storage);

        using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes("Test attachment"));

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            stream.Length,
            stream);

        var validated = await new AttachmentValidator()
            .ValidateContentAsync(upload);

        await Assert.ThrowsAsync<IOException>(() =>
            handler.HandleAsync(
                CreateCommand(),
                upload,
                validated));

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.Comments.AnyAsync());
        Assert.False(await readContext.Attachments.AnyAsync());
        Assert.False(await readContext.OutboxMessages.AnyAsync());
        Assert.Empty(storage.Keys);
    }

    private static CreateCommentWithAttachmentHandler CreateHandler(
        CommentsDbContext context,
        InMemoryFileStorage storage,
        IOutboxWriter? outboxWriter = null)
    {
        return new CreateCommentWithAttachmentHandler(
            new CommentRepository(context),
            new AttachmentRepository(context),
            new EfUnitOfWork(context),
            outboxWriter ?? new OutboxWriter(context),
            storage,
            new DomainEventMapper(),
            new CreateCommentValidator(),
            TimeProvider.System,
            NullLogger<CreateCommentWithAttachmentHandler>.Instance);
    }

    private static CreateCommentCommand CreateCommand()
    {
        return new CreateCommentCommand(
            "TestUser",
            "test@example.com",
            null,
            "Attachment integration test",
            null);
    }
}
