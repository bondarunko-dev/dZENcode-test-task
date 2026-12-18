using Comments.Application.Abstractions.Persistence;
using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Comments.Infrastructure.Persistence.Repositories;

public sealed class AttachmentRepository(
    CommentsDbContext dbContext) : IAttachmentRepository
{
    public void Add(Attachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        dbContext.Attachments.Add(attachment);
    }

    public Task<Attachment?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Attachments
            .SingleOrDefaultAsync(
                attachment => attachment.Id == id,
                cancellationToken);
    }
}
