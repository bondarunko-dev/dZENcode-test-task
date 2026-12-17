using Comments.Application.Abstractions.Persistence;
using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Comments.Infrastructure.Persistence.Repositories;

public sealed class CommentRepository(
    CommentsDbContext dbContext) : ICommentRepository
{
    public Task<bool> ExistsAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Comments
            .AnyAsync(
                comment => comment.Id == id,
                cancellationToken);
    }

    public void Add(Comment comment)
    {
        ArgumentNullException.ThrowIfNull(comment);

        dbContext.Comments.Add(comment);
    }
}
