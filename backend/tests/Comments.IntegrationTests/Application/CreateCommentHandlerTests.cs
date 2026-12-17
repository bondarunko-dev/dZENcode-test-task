using System.Text.Json;
using Comments.Application.Abstractions.Messaging;
using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.Common.Exceptions;
using Comments.Application.IntegrationEvents;
using Comments.Infrastructure.Persistence;
using Comments.Infrastructure.Persistence.Outbox;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Application;

public sealed class CreateCommentHandlerTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_ShouldPersistCommentAndOutbox()
    {
        long commentId;

        await using (var context = CreateDbContext())
        {
            var handler = CreateHandler(context);

            var result = await handler.HandleAsync(CreateCommand());

            Assert.True(result.Id > 0);
            Assert.Equal("TestUser", result.UserName);
            Assert.Null(result.ParentCommentId);
            Assert.False(result.HasReplies);
            Assert.Equal(DateTimeKind.Utc, result.CreatedAt.Kind);

            commentId = result.Id;
        }

        await using var readContext = CreateDbContext();

        var comment = await readContext.Comments.SingleAsync();
        var message = await readContext.OutboxMessages.SingleAsync();

        Assert.Equal(commentId, comment.Id);
        Assert.Equal("CommentCreated.v1", message.Type);
        Assert.Equal(comment.CreatedAt, message.CreatedAt);
        Assert.Null(message.ProcessedAt);
        Assert.Null(message.FailedAt);
        Assert.Equal(0, message.RetryCount);

        using var payload = JsonDocument.Parse(message.Payload);

        Assert.Equal(
            commentId,
            payload.RootElement.GetProperty("commentId").GetInt64());

        Assert.Equal(
            message.Id,
            payload.RootElement.GetProperty("eventId").GetGuid());

        Assert.Equal(
            JsonValueKind.Null,
            payload.RootElement.GetProperty("parentCommentId").ValueKind);
    }

    [Fact]
    public async Task HandleAsync_ShouldPersistNestedComments()
    {
        await using var context = CreateDbContext();

        var handler = CreateHandler(context);

        var root = await handler.HandleAsync(CreateCommand());

        var reply = await handler.HandleAsync(
            CreateCommand(root.Id));

        var nestedReply = await handler.HandleAsync(
            CreateCommand(reply.Id));

        Assert.Equal(root.Id, reply.ParentCommentId);
        Assert.Equal(reply.Id, nestedReply.ParentCommentId);

        await using var readContext = CreateDbContext();

        Assert.Equal(3, await readContext.Comments.CountAsync());
        Assert.Equal(3, await readContext.OutboxMessages.CountAsync());

        var messages = await readContext.OutboxMessages
            .OrderBy(x => x.SequenceNumber)
            .ToListAsync();

        using var payload = JsonDocument.Parse(messages[^1].Payload);

        Assert.Equal(
            nestedReply.Id,
            payload.RootElement.GetProperty("commentId").GetInt64());

        Assert.Equal(
            reply.Id,
            payload.RootElement.GetProperty("parentCommentId").GetInt64());
    }

    [Fact]
    public async Task HandleAsync_ShouldRejectInvalidRequests()
    {
        await using var context = CreateDbContext();

        var handler = CreateHandler(context);

        var invalidCommand = CreateCommand() with
        {
            UserName = "Invalid User!"
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => handler.HandleAsync(invalidCommand));

        Assert.Contains("userName", exception.Errors.Keys);

        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.HandleAsync(CreateCommand(long.MaxValue)));

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.Comments.AnyAsync());
        Assert.False(await readContext.OutboxMessages.AnyAsync());
    }

    [Fact]
    public async Task HandleAsync_ShouldRollbackWhenOutboxInsertFails()
    {
        await using (var context = CreateDbContext())
        {
            var handler = CreateHandler(
                context,
                new InvalidPayloadOutboxWriter(context));

            await Assert.ThrowsAsync<DbUpdateException>(
                () => handler.HandleAsync(CreateCommand()));
        }

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.Comments.AnyAsync());
        Assert.False(await readContext.OutboxMessages.AnyAsync());
    }

    private static CreateCommentHandler CreateHandler(
        CommentsDbContext context,
        IOutboxWriter? outboxWriter = null)
    {
        return new CreateCommentHandler(
            new CommentRepository(context),
            new EfUnitOfWork(context),
            outboxWriter ?? new OutboxWriter(context),
            new DomainEventMapper(),
            new CreateCommentValidator(),
            TimeProvider.System);
    }

    private static CreateCommentCommand CreateCommand(
        long? parentCommentId = null)
    {
        return new CreateCommentCommand(
            "TestUser",
            "test@example.com",
            "https://example.com",
            "Integration test comment",
            parentCommentId);
    }

    private sealed class InvalidPayloadOutboxWriter(
        CommentsDbContext context) : IOutboxWriter
    {
        public void Add(IIntegrationEvent integrationEvent)
        {
            context.OutboxMessages.Add(
                OutboxMessage.Create(
                    integrationEvent.EventId,
                    integrationEvent.EventType,
                    "invalid-json",
                    integrationEvent.OccurredAt));
        }
    }
}
