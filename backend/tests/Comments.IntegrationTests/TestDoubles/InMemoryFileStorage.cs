using Comments.Application.Abstractions.Storage;

namespace Comments.IntegrationTests.TestDoubles;

internal sealed class InMemoryFileStorage : IFileStorage
{
    private readonly Dictionary<string, (byte[] Content, string ContentType)>
        _files = new();

    public IReadOnlyCollection<string> Keys => _files.Keys;

    public Exception? DownloadFailure { get; set; }

    public Exception? UploadFailure { get; set; }

    public async Task UploadAsync(
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (UploadFailure is not null)
        {
            throw UploadFailure;
        }

        using var buffer = new MemoryStream();

        await content.CopyToAsync(buffer, cancellationToken);

        _files[objectKey] = (
            buffer.ToArray(),
            contentType);
    }

    public Task<StoredFile?> DownloadAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (DownloadFailure is not null)
        {
            throw DownloadFailure;
        }

        if (!_files.TryGetValue(objectKey, out var file))
        {
            return Task.FromResult<StoredFile?>(null);
        }

        var stream = new MemoryStream(
            file.Content,
            writable: false);

        return Task.FromResult<StoredFile?>(
            new StoredFile(
                stream,
                file.ContentType,
                file.Content.LongLength,
                stream));
    }

    public Task DeleteAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _files.Remove(objectKey);

        return Task.CompletedTask;
    }

    public Task CheckAvailabilityAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.CompletedTask;
    }
}
