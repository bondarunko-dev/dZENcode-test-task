namespace Comments.Application.Abstractions.Storage;

public sealed class StoredFile(
    Stream content,
    string contentType,
    long contentLength,
    IDisposable owner) : IDisposable
{
    private int _disposed;

    public Stream Content { get; } = content;

    public string ContentType { get; } = contentType;

    public long ContentLength { get; } = contentLength;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            owner.Dispose();
        }
    }
}
