using Comments.Infrastructure.Persistence.Outbox;
using Comments.IntegrationTests.Fixtures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class OutboxPersistenceTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc)
            .AddTicks(1234567);

    [Fact]
    public async Task OutboxMessage_ShouldBePersisted()
    {
        var messageId = await CreateMessageAsync();

        await using var context = CreateDbContext();

        var persisted = await context.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.Id == messageId);

        Assert.Equal(messageId, persisted.Id);
        Assert.Equal("CommentCreated.v1", persisted.Type);
        Assert.Equal("{\"commentId\":1}", persisted.Payload);

        Assert.True(persisted.SequenceNumber > 0);
        Assert.Equal(0, persisted.RetryCount);

        Assert.Equal(UtcNow, persisted.CreatedAt);
        Assert.Equal(UtcNow, persisted.NextAttemptAt);

        Assert.Equal(DateTimeKind.Utc, persisted.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, persisted.NextAttemptAt.Kind);

        Assert.Null(persisted.ProcessedAt);
        Assert.Null(persisted.FailedAt);
        Assert.Null(persisted.ErrorMessage);

        Assert.Equal(8, persisted.RowVersion.Length);
    }

    [Fact]
    public async Task OutboxMessage_ShouldGenerateSequenceNumber()
    {
        await using var context = CreateDbContext();

        var first = CreateMessage();
        var second = CreateMessage();

        context.OutboxMessages.Add(first);

        await context.SaveChangesAsync();

        context.OutboxMessages.Add(second);

        await context.SaveChangesAsync();

        Assert.True(first.SequenceNumber > 0);

        Assert.True(
            second.SequenceNumber > first.SequenceNumber);
    }

    [Fact]
    public async Task OutboxMessage_ShouldBeMarkedAsProcessed()
    {
        var messageId = await CreateMessageAsync();
        var processedAt = UtcNow.AddSeconds(1);

        await using (var context = CreateDbContext())
        {
            var message = await context.OutboxMessages
                .SingleAsync(x => x.Id == messageId);

            message.RegisterFailure(
                "Temporary broker error",
                UtcNow,
                processedAt);

            await context.SaveChangesAsync();

            message.MarkProcessed(processedAt);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.Id == messageId);

        Assert.Equal(processedAt, persisted.ProcessedAt);
        Assert.Equal(
            DateTimeKind.Utc,
            persisted.ProcessedAt!.Value.Kind);

        Assert.Equal(1, persisted.RetryCount);
        Assert.Null(persisted.FailedAt);
        Assert.Null(persisted.ErrorMessage);
    }

    [Fact]
    public async Task OutboxMessage_ShouldScheduleRetry()
    {
        var messageId = await CreateMessageAsync();
        var failedAt = UtcNow.AddSeconds(1);
        var nextAttemptAt = failedAt.AddSeconds(5);

        await using (var context = CreateDbContext())
        {
            var message = await context.OutboxMessages
                .SingleAsync(x => x.Id == messageId);

            message.RegisterFailure(
                "RabbitMQ unavailable",
                failedAt,
                nextAttemptAt);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.Id == messageId);

        Assert.Equal(1, persisted.RetryCount);
        Assert.Equal(nextAttemptAt, persisted.NextAttemptAt);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.NextAttemptAt.Kind);

        Assert.Equal(
            "RabbitMQ unavailable",
            persisted.ErrorMessage);

        Assert.Null(persisted.ProcessedAt);
        Assert.Null(persisted.FailedAt);
    }

    [Fact]
    public async Task OutboxMessage_ShouldBeMarkedAsFailed()
    {
        var messageId = await CreateMessageAsync();
        var failedAt = UtcNow.AddSeconds(1);

        await using (var context = CreateDbContext())
        {
            var message = await context.OutboxMessages
                .SingleAsync(x => x.Id == messageId);

            message.RegisterFailure(
                "Permanent publishing error",
                failedAt,
                null);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.Id == messageId);

        Assert.Equal(failedAt, persisted.FailedAt);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.FailedAt!.Value.Kind);

        Assert.Equal(1, persisted.RetryCount);

        Assert.Equal(
            "Permanent publishing error",
            persisted.ErrorMessage);

        Assert.Null(persisted.ProcessedAt);
    }

    [Fact]
    public async Task OutboxQuery_ShouldReturnOnlyDueMessages()
    {
        var queryTime = UtcNow.AddSeconds(10);

        var pending = CreateMessage();
        var dueRetry = CreateMessage();
        var futureRetry = CreateMessage();
        var processed = CreateMessage();
        var failed = CreateMessage();

        dueRetry.RegisterFailure(
            "Temporary error",
            UtcNow.AddSeconds(1),
            queryTime);

        futureRetry.RegisterFailure(
            "Temporary error",
            UtcNow.AddSeconds(1),
            queryTime.AddMinutes(1));

        processed.MarkProcessed(
            UtcNow.AddSeconds(2));

        failed.RegisterFailure(
            "Permanent error",
            UtcNow.AddSeconds(2),
            null);

        await using (var context = CreateDbContext())
        {
            context.OutboxMessages.AddRange(
                pending,
                dueRetry,
                futureRetry,
                processed,
                failed);

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var messages = await readContext.OutboxMessages
            .AsNoTracking()
            .Where(x =>
                x.ProcessedAt == null &&
                x.FailedAt == null &&
                x.NextAttemptAt <= queryTime)
            .OrderBy(x => x.NextAttemptAt)
            .ThenBy(x => x.CreatedAt)
            .ThenBy(x => x.SequenceNumber)
            .Take(100)
            .ToListAsync();

        Assert.Collection(
            messages,
            message => Assert.Equal(pending.Id, message.Id),
            message => Assert.Equal(dueRetry.Id, message.Id));
    }

    [Fact]
    public async Task OutboxMessage_DuplicateId_ShouldFail()
    {
        var messageId = await CreateMessageAsync();

        await using var context = CreateDbContext();

        var duplicate = OutboxMessage.Create(
            messageId,
            "CommentCreated.v1",
            "{}",
            UtcNow);

        context.OutboxMessages.Add(duplicate);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());

        var sqlException = Assert.IsType<SqlException>(
            exception.GetBaseException());

        Assert.Contains(
            sqlException.Number,
            new[] { 2601, 2627 });

        await using var readContext = CreateDbContext();

        Assert.Equal(
            1,
            await readContext.OutboxMessages.CountAsync());
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("[]")]
    public async Task OutboxMessage_InvalidJson_ShouldFail(
        string payload)
    {
        await using var context = CreateDbContext();

        var message = OutboxMessage.Create(
            Guid.NewGuid(),
            "CommentCreated.v1",
            payload,
            UtcNow);

        context.OutboxMessages.Add(message);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());

        var sqlException = Assert.IsType<SqlException>(
            exception.GetBaseException());

        Assert.Equal(547, sqlException.Number);

        Assert.Contains(
            "CK_OutboxMessages_Payload",
            sqlException.Message);

        await using var readContext = CreateDbContext();

        Assert.False(
            await readContext.OutboxMessages.AnyAsync());
    }

    [Fact]
    public async Task ResetDatabase_ShouldRemoveOutboxMessages()
    {
        await CreateMessageAsync();

        await Fixture.ResetDatabaseAsync();

        await using var context = CreateDbContext();

        Assert.False(
            await context.OutboxMessages.AnyAsync());

        Assert.NotEmpty(
            await context.Database.GetAppliedMigrationsAsync());
    }

    private static OutboxMessage CreateMessage()
    {
        return OutboxMessage.Create(
            Guid.NewGuid(),
            "CommentCreated.v1",
            "{\"commentId\":1}",
            UtcNow);
    }

    private async Task<Guid> CreateMessageAsync()
    {
        await using var context = CreateDbContext();

        var message = CreateMessage();

        context.OutboxMessages.Add(message);

        await context.SaveChangesAsync();

        return message.Id;
    }
}
