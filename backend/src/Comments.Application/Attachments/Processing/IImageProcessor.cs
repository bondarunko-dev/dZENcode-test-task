namespace Comments.Application.Attachments.Processing;

public interface IImageProcessor
{
    ProcessedImage Process(
        Stream source,
        string contentType,
        CancellationToken cancellationToken = default);
}
