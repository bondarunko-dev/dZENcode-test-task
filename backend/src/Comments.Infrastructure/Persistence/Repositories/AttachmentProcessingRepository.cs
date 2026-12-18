using Comments.Application.Abstractions.Persistence;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Comments.Infrastructure.Persistence.Repositories;

public sealed class AttachmentProcessingRepository(
    CommentsDbContext dbContext) : IAttachmentProcessingRepository
{
    public Task<Attachment?> GetNextPendingAsync(
        CancellationToken cancellationToken = default)
    {
        return dbContext.Attachments
            .Where(attachment =>
                attachment.Status == AttachmentStatus.Pending)
            .OrderBy(attachment => attachment.CreatedAt)
            .ThenBy(attachment => attachment.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Attachment?> GetNextRetryableAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Attachments
            .Where(attachment =>
                attachment.Status == AttachmentStatus.RetryableFailed &&
                attachment.NextAttemptAt <= utcNow)
            .OrderBy(attachment => attachment.NextAttemptAt)
            .ThenBy(attachment => attachment.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Attachment?> GetNextExpiredAsync(
        DateTime expirationThreshold,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Attachments
            .Where(attachment =>
                attachment.Status == AttachmentStatus.Processing &&
                attachment.ProcessingStartedAt <= expirationThreshold)
            .OrderBy(attachment => attachment.ProcessingStartedAt)
            .ThenBy(attachment => attachment.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> TrySaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();

            return false;
        }
    }
}
