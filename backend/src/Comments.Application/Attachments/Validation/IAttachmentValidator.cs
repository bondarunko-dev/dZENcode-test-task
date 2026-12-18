using Comments.Application.Attachments.Models;

namespace Comments.Application.Attachments.Validation;

public interface IAttachmentValidator
{
    void ValidateMetadata(AttachmentUpload attachment);

    Task<ValidatedAttachment> ValidateContentAsync(
        AttachmentUpload attachment,
        CancellationToken cancellationToken = default);
}
