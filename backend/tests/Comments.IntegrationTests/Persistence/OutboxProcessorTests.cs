using System.Text.Json;
using Comments.Infrastructure.Persistence.Outbox;
using Comments.IntegrationTests.Collections;
using Comments.IntegrationTests.Fixtures;
using Comments.IntegrationTests.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Comments.IntegrationTests.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class OutboxProcessorTests(
    SqlServerFixture fixture) : IAsyncLifetime
{
    private readonly ManualTimeProvider _clock = new(
        new DateTimeOffset(
            2026, 12, 19, 10, 0, 0,
            TimeSpan.Zero));

    private readonly RecordingIntegrationEventPublisher _publisher =
        new();

    private DateTime UtcNow =>
        _clock.GetUtcNow().UtcDateTime;

    public Task InitializeAsync()
    {
        return fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ProcessNextAsync_EmptyOutbox_ShouldReturnNoMessage()
    {
        var result = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.NoMessage,
            result);

        Assert.Empty(_publisher.Attempts);
    }

    [Fact]
    public async Task ProcessNextAsync_Success_ShouldMarkMessageProcessed()
    {
        var message = CreateMessage(UtcNow);

        await SeedAsync(message);

        var result = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.Published,
            result);

        var published = Assert.Single(_publisher.Attempts);

        Assert.Equal(message.Id, published.MessageId);
        Assert.Equal(message.Type, published.EventType);
        Assert.Equal(message.Payload, published.Payload);

        var saved = await ReadAsync(message.Id);

        Assert.Equal(UtcNow, saved.ProcessedAt);
        Assert.Equal(0, saved.RetryCount);
        Assert.Null(saved.FailedAt);
        Assert.Null(saved.ErrorMessage);
    }

    [Fact]
    public async Task ProcessNextAsync_PublicationFailure_ShouldScheduleRetry()
    {
        var message = CreateMessage(UtcNow);

        await SeedAsync(message);

        _publisher.Failure =
            new InvalidOperationException(
                "RabbitMQ is unavailable.");

        var result = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.RetryScheduled,
            result);

        Assert.Single(_publisher.Attempts);

        var saved = await ReadAsync(message.Id);

        Assert.Null(saved.ProcessedAt);
        Assert.Null(saved.FailedAt);
        Assert.Equal(1, saved.RetryCount);
        Assert.Equal(
            UtcNow.AddSeconds(2),
            saved.NextAttemptAt);

        Assert.Equal(
            "RabbitMQ is unavailable.",
            saved.ErrorMessage);
    }

    [Fact]
    public async Task ProcessNextAsync_Retry_ShouldWaitUntilNextAttempt()
    {
        var message = CreateMessage(UtcNow);

        await SeedAsync(message);

        _publisher.Failure =
            new InvalidOperationException(
                "Temporary RabbitMQ failure.");

        var first = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.RetryScheduled,
            first);

        _publisher.Failure = null;

        _clock.Advance(TimeSpan.FromSeconds(1));

        var tooEarly = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.NoMessage,
            tooEarly);

        Assert.Single(_publisher.Attempts);

        _clock.Advance(TimeSpan.FromSeconds(1));

        var retry = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.Published,
            retry);

        Assert.Equal(2, _publisher.Attempts.Count);

        var saved = await ReadAsync(message.Id);

        Assert.Equal(UtcNow, saved.ProcessedAt);
        Assert.Equal(1, saved.RetryCount);
        Assert.Null(saved.ErrorMessage);
        Assert.Null(saved.FailedAt);
    }

    [Fact]
    public async Task ProcessNextAsync_UnavailableMessages_ShouldBeIgnored()
    {
        var processed = CreateMessage(UtcNow);
        processed.MarkProcessed(UtcNow);

        var failed = CreateMessage(UtcNow);

        failed.RegisterFailure(
            "Permanent failure.",
            UtcNow,
            nextAttemptAt: null);

        var delayed = CreateMessage(UtcNow);

        delayed.RegisterFailure(
            "Temporary failure.",
            UtcNow,
            UtcNow.AddMinutes(1));

        await SeedAsync(processed, failed, delayed);

        var result = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.NoMessage,
            result);

        Assert.Empty(_publisher.Attempts);
    }

    [Fact]
    public async Task ProcessNextAsync_MultipleMessages_ShouldProcessOldestFirst()
    {
        var newer = CreateMessage(
            UtcNow.AddSeconds(-10));

        var older = CreateMessage(
            UtcNow.AddSeconds(-20));

        await SeedAsync(newer, older);

        var first = await ProcessAsync();
        var second = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.Published,
            first);

        Assert.Equal(
            OutboxProcessingResult.Published,
            second);

        Assert.Equal(2, _publisher.Attempts.Count);

        Assert.Equal(
            older.Id,
            _publisher.Attempts[0].MessageId);

        Assert.Equal(
            newer.Id,
            _publisher.Attempts[1].MessageId);
    }

    [Fact]
    public async Task ProcessNextAsync_ConcurrentUpdate_ShouldReturnConcurrencyConflict()
    {
        var message = CreateMessage(UtcNow);

        await SeedAsync(message);

        _publisher.BeforeComplete = async cancellationToken =>
        {
            await using var context =
                fixture.CreateDbContext();

            var concurrentMessage = await context.OutboxMessages
                .SingleAsync(
                    item => item.Id == message.Id,
                    cancellationToken);

            concurrentMessage.MarkProcessed(UtcNow);

            await context.SaveChangesAsync(
                cancellationToken);
        };

        var result = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.ConcurrencyConflict,
            result);

        var saved = await ReadAsync(message.Id);

        Assert.NotNull(saved.ProcessedAt);
        Assert.Equal(0, saved.RetryCount);
    }

    [Fact]
    public async Task ProcessNextAsync_Cancellation_ShouldLeaveMessagePending()
    {
        var message = CreateMessage(UtcNow);

        await SeedAsync(message);

        using var cancellation =
            new CancellationTokenSource();

        _publisher.BeforeComplete = token =>
        {
            cancellation.Cancel();

            return Task.FromCanceled(token);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ProcessAsync(cancellation.Token));

        var saved = await ReadAsync(message.Id);

        Assert.Null(saved.ProcessedAt);
        Assert.Null(saved.FailedAt);
        Assert.Equal(0, saved.RetryCount);
        Assert.Null(saved.ErrorMessage);
    }

    [Fact]
    public async Task ProcessNextAsync_InvalidRoutingKey_ShouldMarkPermanentFailure()
    {
        var message = OutboxMessage.Create(
            Guid.NewGuid(),
            new string('\u00E9', 130),
            "{}",
            UtcNow);

        await SeedAsync(message);

        var result = await ProcessAsync();

        Assert.Equal(
            OutboxProcessingResult.PermanentlyFailed,
            result);

        Assert.Empty(_publisher.Attempts);

        var saved = await ReadAsync(message.Id);

        Assert.Null(saved.ProcessedAt);
        Assert.NotNull(saved.FailedAt);
        Assert.Equal(1, saved.RetryCount);

        Assert.Equal(
            "Invalid RabbitMQ routing key.",
            saved.ErrorMessage);
    }

    private static OutboxMessage CreateMessage(
        DateTime createdAt)
    {
        var id = Guid.NewGuid();

        var payload = JsonSerializer.Serialize(
            new
            {
                eventId = id,
                commentId = 1L
            });

        return OutboxMessage.Create(
            id,
            "comments.created.v1",
            payload,
            createdAt);
    }

    private async Task SeedAsync(
        params OutboxMessage[] messages)
    {
        await using var context =
            fixture.CreateDbContext();

        context.OutboxMessages.AddRange(messages);

        await context.SaveChangesAsync();
    }

    private async Task<OutboxMessage> ReadAsync(Guid id)
    {
        await using var context =
            fixture.CreateDbContext();

        return await context.OutboxMessages
            .AsNoTracking()
            .SingleAsync(message => message.Id == id);
    }

    private async Task<OutboxProcessingResult> ProcessAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context =
            fixture.CreateDbContext();

        var processor = new OutboxProcessor(
            context,
            _publisher,
            _clock,
            NullLogger<OutboxProcessor>.Instance);

        return await processor.ProcessNextAsync(
            cancellationToken);
    }
}
