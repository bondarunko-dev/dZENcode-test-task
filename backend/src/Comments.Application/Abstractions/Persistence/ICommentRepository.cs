using Comments.Domain.Entities;

namespace Comments.Application.Abstractions.Persistence;

public interface ICommentRepository
{
    Task<bool> ExistsAsync(
        long id,
        CancellationToken cancellationToken = default);

    void Add(Comment comment);
}
