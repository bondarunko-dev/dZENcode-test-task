using System.Net;
using System.Text;
using Comments.Api.Controllers;
using Comments.Api.ExceptionHandling;
using Comments.Api.Security;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.Abstractions.Storage;
using Comments.Application.Attachments.Queries.GetAttachmentContent;
using Comments.Application.Common.Exceptions;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.Infrastructure.Persistence;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Attachments;
using Comments.IntegrationTests.Fixtures;
using ImageMagick;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.IntegrationTests.Api;

public sealed class AttachmentsControllerTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("text/plain")]
    [InlineData("image/png")]
    public async Task GetContent_ReadyAttachment_ReturnsContentAndHeaders(
        string contentType)
    {
        var bytes = contentType == "text/plain"
            ? Encoding.UTF8.GetBytes("<script>Test</script>\nSecond line")
            : TestImageFactory.Create(100, 100, MagickFormat.Png);

        var storage = new TrackingContentStorage(bytes, contentType);

        var id = await CreateAttachmentAsync(
            AttachmentStatus.Ready,
            contentType,
            bytes.LongLength);

        await using var app = await CreateApplicationAsync(storage);

        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            $"/api/attachments/{id}/content");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(
            contentType,
            response.Content.Headers.ContentType?.MediaType);

        Assert.Equal(
            "inline",
            response.Content.Headers.ContentDisposition?.DispositionType);

        Assert.Equal(
            "nosniff",
            Assert.Single(
                response.Headers.GetValues("X-Content-Type-Options")));

        Assert.True(response.Headers.CacheControl?.NoStore);

        if (contentType == "text/plain")
        {
            Assert.Equal(
                "utf-8",
                response.Content.Headers.ContentType?.CharSet);
        }

        Assert.Equal(
            bytes,
            await response.Content.ReadAsByteArrayAsync());

        await storage.Disposed.WaitAsync(
            TimeSpan.FromSeconds(5));

        Assert.Equal(1, storage.DownloadCalls);
    }

    [Theory]
    [InlineData(0L, HttpStatusCode.BadRequest)]
    [InlineData(-1L, HttpStatusCode.BadRequest)]
    [InlineData(long.MaxValue, HttpStatusCode.NotFound)]
    public async Task GetContent_InvalidOrMissingId_ReturnsExpectedStatus(
        long id,
        HttpStatusCode expectedStatus)
    {
        var storage = new TrackingContentStorage(
            [1, 2, 3],
            "image/png");

        await using var app = await CreateApplicationAsync(storage);

        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            $"/api/attachments/{id}/content");

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(0, storage.DownloadCalls);
    }

    [Theory]
    [InlineData(AttachmentStatus.Pending)]
    [InlineData(AttachmentStatus.Processing)]
    [InlineData(AttachmentStatus.RetryableFailed)]
    [InlineData(AttachmentStatus.Failed)]
    public async Task GetContent_NotReady_ReturnsConflict(
        AttachmentStatus status)
    {
        var storage = new TrackingContentStorage(
            [1, 2, 3],
            "image/png");

        var id = await CreateAttachmentAsync(
            status,
            "image/png",
            3);

        await using var app = await CreateApplicationAsync(storage);

        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            $"/api/attachments/{id}/content");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        Assert.Equal(0, storage.DownloadCalls);
    }

    [Theory]
    [InlineData("image/png", "image/jpeg", 3L)]
    [InlineData("image/png", "image/png", 100L)]
    [InlineData(
        "application/octet-stream",
        "application/octet-stream",
        3L)]
    public async Task GetContent_InvalidStorageMetadata_ReturnsUnavailable(
        string databaseContentType,
        string storageContentType,
        long databaseSize)
    {
        var storage = new TrackingContentStorage(
            [1, 2, 3],
            storageContentType);

        var id = await CreateAttachmentAsync(
            AttachmentStatus.Ready,
            databaseContentType,
            databaseSize);

        await using var app = await CreateApplicationAsync(storage);

        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            $"/api/attachments/{id}/content");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);

        await storage.Disposed.WaitAsync(
            TimeSpan.FromSeconds(5));

        Assert.Equal(1, storage.DownloadCalls);
    }

    [Fact]
    public async Task GetContent_MissingStorageObject_ReturnsUnavailable()
    {
        var storage = new TrackingContentStorage(
            [1, 2, 3],
            "image/png")
        {
            Missing = true
        };

        var id = await CreateAttachmentAsync(
            AttachmentStatus.Ready,
            "image/png",
            3);

        await using var app = await CreateApplicationAsync(storage);

        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            $"/api/attachments/{id}/content");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);

        Assert.Equal(1, storage.DownloadCalls);
    }

    [Fact]
    public async Task GetContent_StorageUnavailable_Returns503()
    {
        var storage = new TrackingContentStorage(
            [1, 2, 3],
            "image/png")
        {
            Unavailable = true
        };

        var id = await CreateAttachmentAsync(
            AttachmentStatus.Ready,
            "image/png",
            3);

        await using var app = await CreateApplicationAsync(storage);

        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            $"/api/attachments/{id}/content");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);

        Assert.Equal(1, storage.DownloadCalls);
    }

    private async Task<WebApplication> CreateApplicationAsync(
        IFileStorage storage)
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:CaptchaPermitLimit"] = "20",
                ["RateLimiting:CommentWritePermitLimit"] = "10",
                ["RateLimiting:CommentReadPermitLimit"] = "120",
                ["RateLimiting:WindowSeconds"] = "60",
                ["RateLimiting:SegmentsPerWindow"] = "6"
            });

        builder.Services.AddSingleton<TimeProvider>(
            TimeProvider.System);

        builder.Services.AddSingleton<IFileStorage>(storage);

        builder.Services.AddScoped<CommentsDbContext>(
            _ => CreateDbContext());

        builder.Services.AddScoped<
            IAttachmentRepository,
            AttachmentRepository>();

        builder.Services.AddScoped<GetAttachmentContentHandler>();

        builder.Services.AddControllers()
            .AddApplicationPart(
                typeof(AttachmentsController).Assembly);

        builder.Services.AddProblemDetails();

        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        builder.Services.AddApplicationRateLimiting(
            builder.Configuration);

        var app = builder.Build();

        app.UseExceptionHandler();

        app.UseRouting();
        app.UseRateLimiter();

        app.MapControllers();

        await app.StartAsync();

        return app;
    }

    private async Task<long> CreateAttachmentAsync(
        AttachmentStatus status,
        string contentType,
        long size)
    {
        await using var context = CreateDbContext();

        var comment = Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Attachment content test",
            UtcNow);

        context.Comments.Add(comment);

        await context.SaveChangesAsync();

        var attachment = Attachment.Create(
            comment,
            "test-file",
            contentType,
            "originals/test-file",
            size,
            UtcNow);

        context.Attachments.Add(attachment);

        await context.SaveChangesAsync();

        if (status != AttachmentStatus.Pending)
        {
            attachment.StartProcessing(UtcNow.AddSeconds(1));
        }

        switch (status)
        {
            case AttachmentStatus.Ready:
                attachment.Complete(
                    "processed/test-file",
                    size,
                    UtcNow.AddSeconds(2));
                break;

            case AttachmentStatus.Failed:
                attachment.Fail(
                    "Permanent failure.",
                    true,
                    UtcNow.AddSeconds(2));
                break;

            case AttachmentStatus.RetryableFailed:
                attachment.Fail(
                    "Temporary failure.",
                    false,
                    UtcNow.AddSeconds(2),
                    UtcNow.AddSeconds(7));
                break;
        }

        await context.SaveChangesAsync();

        return attachment.Id;
    }

    private sealed class TrackingContentStorage(
        byte[] content,
        string contentType) : IFileStorage
    {
        private readonly TaskCompletionSource _disposed =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Missing { get; init; }

        public bool Unavailable { get; init; }

        public int DownloadCalls { get; private set; }

        public Task Disposed => _disposed.Task;

        public Task<StoredFile?> DownloadAsync(
            string objectKey,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            DownloadCalls++;

            if (Unavailable)
            {
                throw new ServiceUnavailableException(
                    "Storage unavailable.");
            }

            if (Missing)
            {
                return Task.FromResult<StoredFile?>(null);
            }

            var stream = new MemoryStream(
                content,
                writable: false);

            return Task.FromResult<StoredFile?>(
                new StoredFile(
                    stream,
                    contentType,
                    content.LongLength,
                    new TrackingOwner(stream, _disposed)));
        }

        public Task UploadAsync(
            string objectKey,
            Stream content,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task DeleteAsync(
            string objectKey,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task CheckAvailabilityAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class TrackingOwner(
        Stream stream,
        TaskCompletionSource disposed) : IDisposable
    {
        public void Dispose()
        {
            stream.Dispose();
            disposed.TrySetResult();
        }
    }
}
