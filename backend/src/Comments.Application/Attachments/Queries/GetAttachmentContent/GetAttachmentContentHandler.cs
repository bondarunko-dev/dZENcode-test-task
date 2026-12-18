using Comments.Application.Abstractions.Persistence;
using Comments.Application.Abstractions.Storage;
using Comments.Application.Common.Exceptions;
using Comments.Domain.Enums;

namespace Comments.Application.Attachments.Queries.GetAttachmentContent;

public sealed class GetAttachmentContentHandler(
    IAttachmentRepository repository,
    IFileStorage fileStorage)
{
    public async Task<StoredFile> HandleAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["id"] =
                    [
                        "Attachment ID must be greater than zero."
                    ]
                });
        }

        var attachment = await repository.GetByIdAsync(
            id,
            cancellationToken);

        if (attachment is null)
        {
            throw new NotFoundException(
                $"Attachment {id} was not found.");
        }

        if (attachment.Status != AttachmentStatus.Ready)
        {
            var message = attachment.Status == AttachmentStatus.Failed
                ? "Attachment processing has failed."
                : "Attachment is not ready for viewing.";

            throw new AttachmentNotReadyException(message);
        }

        if (string.IsNullOrWhiteSpace(attachment.ProcessedObjectKey) ||
            attachment.ProcessedSize is null)
        {
            throw new ServiceUnavailableException(
                "Attachment content is unavailable.");
        }

        var file = await fileStorage.DownloadAsync(
            attachment.ProcessedObjectKey,
            cancellationToken);

        if (file is null)
        {
            throw new ServiceUnavailableException(
                "Attachment content is unavailable.");
        }

        if (file.ContentLength != attachment.ProcessedSize ||
            !string.Equals(
                file.ContentType,
                attachment.ContentType,
                StringComparison.OrdinalIgnoreCase) ||
            file.ContentType is not
                ("image/jpeg" or "image/png" or "image/gif" or "text/plain"))
        {
            file.Dispose();

            throw new ServiceUnavailableException(
                "Attachment content does not match its metadata.");
        }

        return file;
    }
}
