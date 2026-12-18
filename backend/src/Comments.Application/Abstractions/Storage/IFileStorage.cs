namespace Comments.Application.Abstractions.Storage;

public interface IFileStorage
{
    Task UploadAsync(
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<StoredFile?> DownloadAsync(
        string objectKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string objectKey,
        CancellationToken cancellationToken = default);

    Task CheckAvailabilityAsync(
        CancellationToken cancellationToken = default);
}
