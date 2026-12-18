using Comments.Application.Abstractions.Messaging;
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
using Microsoft.Extensions.Logging.Abstractions;

namespace Comments.IntegrationTests.Application;

public sealed class AttachmentProcessingHandlerTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset InitialTime =
        new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private const string OriginalKey = "originals/test-file";

    [Fact]
    public async Task HandleAsync_Text_ReusesOriginalObject()
    {
        var storage = new InMemoryFileStorage();
        var clock = new ManualTimeProvider(InitialTime);

        var id = await CreateAttachmentAsync(
            storage,
            "text/plain");

        await ProcessNextAsync(storage, clock);

        var result = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Ready, result.Status);
        Assert.Equal(OriginalKey, result.ProcessedObjectKey);
        Assert.Equal(result.OriginalSize, result.ProcessedSize);
        Assert.Equal(1, result.ProcessingAttempts);
        Assert.Single(storage.Keys);

        await AssertSingleOutboxEventAsync(
            "AttachmentProcessed.v1");
    }

    [Fact]
    public async Task HandleAsync_Image_CreatesProcessedObject()
    {
        var storage = new InMemoryFileStorage();
        var clock = new ManualTimeProvider(InitialTime);

        var id = await CreateAttachmentAsync(storage);

        await ProcessNextAsync(storage, clock);

        var result = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Ready, result.Status);
        Assert.NotNull(result.ProcessedObjectKey);

        Assert.StartsWith(
            $"processed/{id}/",
            result.ProcessedObjectKey);

        Assert.Equal(2L, result.ProcessedSize);
        Assert.Equal(2, storage.Keys.Count);
        Assert.Contains(result.ProcessedObjectKey, storage.Keys);
        Assert.Contains(OriginalKey, storage.Keys);

        await AssertSingleOutboxEventAsync(
            "AttachmentProcessed.v1");
    }

    [Fact]
    public async Task HandleAsync_TransientError_RetriesSuccessfully()
    {
        var storage = new InMemoryFileStorage();
        var clock = new ManualTimeProvider(InitialTime);

        var id = await CreateAttachmentAsync(storage);

        storage.DownloadFailure =
            new IOException("Temporary storage failure.");

        await ProcessNextAsync(storage, clock);

        var failed = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.RetryableFailed, failed.Status);
        Assert.Equal(1, failed.ProcessingAttempts);
        Assert.Equal(
            InitialTime.UtcDateTime.AddSeconds(5),
            failed.NextAttemptAt);

        await using (var context = CreateDbContext())
        {
            Assert.Null(
                await CreateClaimHandler(context, clock).ClaimAsync());

            Assert.False(await context.OutboxMessages.AnyAsync());
        }

        storage.DownloadFailure = null;
        clock.Advance(TimeSpan.FromSeconds(5));

        await ProcessNextAsync(storage, clock);

        var result = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Ready, result.Status);
        Assert.Equal(2, result.ProcessingAttempts);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.NextAttemptAt);
        Assert.Null(result.ProcessingStartedAt);

        await AssertSingleOutboxEventAsync(
            "AttachmentProcessed.v1");
    }

    [Fact]
    public async Task HandleAsync_FiveFailures_StopsRetrying()
    {
        var storage = new InMemoryFileStorage();
        var clock = new ManualTimeProvider(InitialTime);

        var id = await CreateAttachmentAsync(storage);

        storage.DownloadFailure =
            new IOException("Storage unavailable.");

        for (var attempt = 1;
             attempt <= AttachmentProcessingPolicy.MaxAttempts;
             attempt++)
        {
            await ProcessNextAsync(storage, clock);

            var result = await ReadAttachmentAsync(id);

            Assert.Equal(attempt, result.ProcessingAttempts);

            if (attempt < AttachmentProcessingPolicy.MaxAttempts)
            {
                Assert.Equal(
                    AttachmentStatus.RetryableFailed,
                    result.Status);

                clock.Advance(
                    AttachmentProcessingPolicy.GetRetryDelay(attempt));
            }
            else
            {
                Assert.Equal(
                    AttachmentStatus.Failed,
                    result.Status);

                Assert.Null(result.NextAttemptAt);
            }
        }

        clock.Advance(TimeSpan.FromHours(1));

        await using var context = CreateDbContext();

        Assert.Null(
            await CreateClaimHandler(context, clock).ClaimAsync());

        Assert.Single(storage.Keys);

        await AssertSingleOutboxEventAsync(
            "AttachmentProcessingFailed.v1");
    }

    [Fact]
    public async Task HandleAsync_MissingOriginal_FailsImmediately()
    {
        var storage = new InMemoryFileStorage();
        var clock = new ManualTimeProvider(InitialTime);

        var id = await CreateAttachmentAsync(storage);

        await storage.DeleteAsync(OriginalKey);

        await ProcessNextAsync(storage, clock);

        var result = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Failed, result.Status);
        Assert.Equal(1, result.ProcessingAttempts);
        Assert.Null(result.NextAttemptAt);

        await AssertSingleOutboxEventAsync(
            "AttachmentProcessingFailed.v1");
    }

    [Fact]
    public async Task HandleAsync_StaleWorker_CannotOverwriteNewResult()
    {
        var storage = new InMemoryFileStorage();

        var staleClock = new ManualTimeProvider(InitialTime);

        var currentClock = new ManualTimeProvider(
            InitialTime.AddMinutes(6));

        var id = await CreateAttachmentAsync(storage);

        await using var staleContext = CreateDbContext();

        var staleAttachment = await CreateClaimHandler(
                staleContext,
                staleClock)
            .ClaimAsync();

        Assert.NotNull(staleAttachment);

        await ProcessNextAsync(storage, currentClock);

        var completed = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Ready, completed.Status);
        Assert.Equal(2, completed.ProcessingAttempts);

        var winningKey = completed.ProcessedObjectKey;

        Assert.NotNull(winningKey);

        // The stale clock deliberately bypasses the local lease check.
        // SQL Server RowVersion must still reject the obsolete write.
        await CreateProcessingHandler(
                staleContext,
                storage,
                staleClock)
            .HandleAsync(staleAttachment);

        var persisted = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Ready, persisted.Status);
        Assert.Equal(2, persisted.ProcessingAttempts);
        Assert.Equal(winningKey, persisted.ProcessedObjectKey);

        Assert.Equal(2, storage.Keys.Count);
        Assert.Contains(OriginalKey, storage.Keys);
        Assert.Contains(winningKey, storage.Keys);

        await AssertSingleOutboxEventAsync(
            "AttachmentProcessed.v1");
    }

    [Fact]
    public async Task HandleAsync_OutboxFailure_DoesNotPersistCompletion()
    {
        var storage = new InMemoryFileStorage();
        var clock = new ManualTimeProvider(InitialTime);

        var id = await CreateAttachmentAsync(storage);

        await using (var context = CreateDbContext())
        {
            var attachment = await CreateClaimHandler(context, clock)
                .ClaimAsync();

            Assert.NotNull(attachment);

            var handler = CreateProcessingHandler(
                context,
                storage,
                clock,
                new InvalidPayloadOutboxWriter(context));

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                handler.HandleAsync(attachment));
        }

        var persisted = await ReadAttachmentAsync(id);

        Assert.Equal(AttachmentStatus.Processing, persisted.Status);
        Assert.Null(persisted.ProcessedObjectKey);
        Assert.Null(persisted.ProcessedSize);
        Assert.Null(persisted.ProcessedAt);

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.OutboxMessages.AnyAsync());

        // Completion failure retains the uploaded object for reconciliation.
        Assert.Equal(2, storage.Keys.Count);
    }

    private async Task ProcessNextAsync(
        InMemoryFileStorage storage,
        TimeProvider clock)
    {
        await using var context = CreateDbContext();

        var attachment = await CreateClaimHandler(
                context,
                clock)
            .ClaimAsync();

        Assert.NotNull(attachment);

        await CreateProcessingHandler(
                context,
                storage,
                clock)
            .HandleAsync(attachment);
    }

    private static AttachmentClaimHandler CreateClaimHandler(
        CommentsDbContext context,
        TimeProvider clock)
    {
        return new AttachmentClaimHandler(
            new AttachmentProcessingRepository(context),
            new OutboxWriter(context),
            new DomainEventMapper(),
            clock);
    }

    private static AttachmentProcessingHandler CreateProcessingHandler(
        CommentsDbContext context,
        InMemoryFileStorage storage,
        TimeProvider clock,
        IOutboxWriter? writer = null)
    {
        return new AttachmentProcessingHandler(
            new AttachmentProcessingRepository(context),
            storage,
            new StubImageProcessor(),
            writer ?? new OutboxWriter(context),
            new DomainEventMapper(),
            clock,
            NullLogger<AttachmentProcessingHandler>.Instance);
    }

    private async Task<long> CreateAttachmentAsync(
        InMemoryFileStorage storage,
        string contentType = "image/png")
    {
        await using var context = CreateDbContext();

        var comment = Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Processing integration test",
            InitialTime.UtcDateTime);

        context.Comments.Add(comment);

        await context.SaveChangesAsync();

        byte[] bytes = [1, 2, 3, 4];

        using var stream = new MemoryStream(bytes);

        await storage.UploadAsync(
            OriginalKey,
            stream,
            contentType);

        var attachment = Attachment.Create(
            comment,
            contentType == "text/plain"
                ? "document.txt"
                : "image.png",
            contentType,
            OriginalKey,
            bytes.LongLength,
            InitialTime.UtcDateTime);

        context.Attachments.Add(attachment);

        await context.SaveChangesAsync();

        return attachment.Id;
    }

    private async Task<Attachment> ReadAttachmentAsync(long id)
    {
        await using var context = CreateDbContext();

        return await context.Attachments
            .AsNoTracking()
            .SingleAsync(attachment => attachment.Id == id);
    }

    private async Task AssertSingleOutboxEventAsync(string eventType)
    {
        await using var context = CreateDbContext();

        var message = await context.OutboxMessages.SingleAsync();

        Assert.Equal(eventType, message.Type);
    }

    private sealed class StubImageProcessor : IImageProcessor
    {
        public ProcessedImage Process(
            Stream source,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return new ProcessedImage(
                [10, 20],
                contentType,
                ".png",
                320,
                240,
                1);
        }
    }
}
