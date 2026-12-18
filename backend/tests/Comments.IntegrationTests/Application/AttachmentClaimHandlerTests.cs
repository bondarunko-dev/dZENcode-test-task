using Comments.Application.Abstractions.Persistence;
using Comments.Application.Attachments.Processing;
using Comments.Application.IntegrationEvents;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.Infrastructure.Persistence;
using Comments.Infrastructure.Persistence.Outbox;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Fixtures;
using Comments.IntegrationTests.TestDoubles;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Application;

public sealed class AttachmentClaimHandlerTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset InitialTime =
        new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ClaimAsync_EmptyQueue_ReturnsNull()
    {
        await using var context = CreateDbContext();

        var clock = new ManualTimeProvider(InitialTime);

        var handler = CreateHandler(context, clock);

        Assert.Null(await handler.ClaimAsync());
    }

    [Fact]
    public async Task ClaimAsync_ConcurrentSnapshots_OnlyOneClaimSucceeds()
    {
        var id = await CreatePendingAttachmentAsync();

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var firstRepository =
            new AttachmentProcessingRepository(firstContext);

        var secondRepository =
            new AttachmentProcessingRepository(secondContext);

        var firstSnapshot =
            await firstRepository.GetNextPendingAsync();

        var secondSnapshot =
            await secondRepository.GetNextPendingAsync();

        Assert.NotNull(firstSnapshot);
        Assert.NotNull(secondSnapshot);

        Assert.Equal(
            firstSnapshot.RowVersion,
            secondSnapshot.RowVersion);

        var clock = new ManualTimeProvider(InitialTime);

        var firstHandler = new AttachmentClaimHandler(
            new SnapshotRepository(firstRepository, firstSnapshot),
            new OutboxWriter(firstContext),
            new DomainEventMapper(),
            clock);

        var secondHandler = new AttachmentClaimHandler(
            new SnapshotRepository(secondRepository, secondSnapshot),
            new OutboxWriter(secondContext),
            new DomainEventMapper(),
            clock);

        var firstResult = await firstHandler.ClaimAsync();
        var secondResult = await secondHandler.ClaimAsync();

        Assert.NotNull(firstResult);
        Assert.Null(secondResult);

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .SingleAsync(attachment => attachment.Id == id);

        Assert.Equal(AttachmentStatus.Processing, persisted.Status);
        Assert.Equal(1, persisted.ProcessingAttempts);
        Assert.Empty(await readContext.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task ClaimAsync_ExpiredLease_IsRecovered()
    {
        var id = await CreatePendingAttachmentAsync();

        var clock = new ManualTimeProvider(InitialTime);

        await using (var context = CreateDbContext())
        {
            var claimed = await CreateHandler(context, clock)
                .ClaimAsync();

            Assert.NotNull(claimed);
            Assert.Equal(1, claimed.ProcessingAttempts);
        }

        clock.Advance(TimeSpan.FromMinutes(6));

        await using (var context = CreateDbContext())
        {
            var recovered = await CreateHandler(context, clock)
                .ClaimAsync();

            Assert.NotNull(recovered);
            Assert.Equal(id, recovered.Id);
            Assert.Equal(AttachmentStatus.Processing, recovered.Status);
            Assert.Equal(2, recovered.ProcessingAttempts);
            Assert.Equal(
                clock.GetUtcNow().UtcDateTime,
                recovered.ProcessingStartedAt);
        }
    }

    [Fact]
    public async Task ClaimAsync_ExpiredFinalAttempt_BecomesFailed()
    {
        var id = await CreatePendingAttachmentAsync();

        var clock = new ManualTimeProvider(InitialTime);

        for (var attempt = 1;
             attempt <= AttachmentProcessingPolicy.MaxAttempts;
             attempt++)
        {
            await using var context = CreateDbContext();

            var claimed = await CreateHandler(context, clock)
                .ClaimAsync();

            Assert.NotNull(claimed);
            Assert.Equal(attempt, claimed.ProcessingAttempts);

            clock.Advance(TimeSpan.FromMinutes(6));
        }

        await using (var context = CreateDbContext())
        {
            var result = await CreateHandler(context, clock)
                .ClaimAsync();

            Assert.Null(result);
        }

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .SingleAsync(attachment => attachment.Id == id);

        Assert.Equal(AttachmentStatus.Failed, persisted.Status);
        Assert.Equal(5, persisted.ProcessingAttempts);
        Assert.Null(persisted.ProcessingStartedAt);
        Assert.Null(persisted.NextAttemptAt);

        var message = await readContext.OutboxMessages.SingleAsync();

        Assert.Equal(
            "AttachmentProcessingFailed.v1",
            message.Type);
    }

    private static AttachmentClaimHandler CreateHandler(
        CommentsDbContext context,
        TimeProvider clock)
    {
        return new AttachmentClaimHandler(
            new AttachmentProcessingRepository(context),
            new OutboxWriter(context),
            new DomainEventMapper(),
            clock);
    }

    private async Task<long> CreatePendingAttachmentAsync()
    {
        await using var context = CreateDbContext();

        var comment = Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Claim test",
            InitialTime.UtcDateTime);

        context.Comments.Add(comment);

        await context.SaveChangesAsync();

        var attachment = Attachment.Create(
            comment,
            "image.png",
            "image/png",
            "originals/image.png",
            100,
            InitialTime.UtcDateTime);

        context.Attachments.Add(attachment);

        await context.SaveChangesAsync();

        return attachment.Id;
    }

    private sealed class SnapshotRepository(
        IAttachmentProcessingRepository inner,
        Attachment snapshot) : IAttachmentProcessingRepository
    {
        public Task<Attachment?> GetNextPendingAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Attachment?>(snapshot);
        }

        public Task<Attachment?> GetNextRetryableAsync(
            DateTime utcNow,
            CancellationToken cancellationToken = default)
        {
            return inner.GetNextRetryableAsync(
                utcNow,
                cancellationToken);
        }

        public Task<Attachment?> GetNextExpiredAsync(
            DateTime expirationThreshold,
            CancellationToken cancellationToken = default)
        {
            return inner.GetNextExpiredAsync(
                expirationThreshold,
                cancellationToken);
        }

        public Task<bool> TrySaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return inner.TrySaveChangesAsync(cancellationToken);
        }
    }
}
