using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Application.Common.Models;

namespace Comments.Application.Abstractions.Persistence;

public interface ICommentReadRepository
{
    Task<CommentDto?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CommentDto>> GetRootCommentsAsync(
        GetCommentsQuery query,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<CommentDto, ReplyCursor>> GetRepliesAsync(
        GetRepliesQuery query,
        CancellationToken cancellationToken = default);
}
