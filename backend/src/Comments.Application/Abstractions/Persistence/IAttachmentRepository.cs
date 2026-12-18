using Comments.Domain.Entities;

namespace Comments.Application.Abstractions.Persistence;

public interface IAttachmentRepository
{
    void Add(Attachment attachment);

    Task<Attachment?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default);
}
