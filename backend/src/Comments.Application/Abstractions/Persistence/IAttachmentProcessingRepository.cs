using Comments.Domain.Entities;

namespace Comments.Application.Abstractions.Persistence;

public interface IAttachmentProcessingRepository
{
    Task<Attachment?> GetNextPendingAsync(
        CancellationToken cancellationToken = default);

    Task<Attachment?> GetNextRetryableAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task<Attachment?> GetNextExpiredAsync(
        DateTime expirationThreshold,
        CancellationToken cancellationToken = default);

    Task<bool> TrySaveChangesAsync(
        CancellationToken cancellationToken = default);
}
