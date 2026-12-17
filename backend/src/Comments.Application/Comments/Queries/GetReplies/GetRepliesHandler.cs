using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Models;
using Comments.Application.Common.Exceptions;
using Comments.Application.Common.Models;

namespace Comments.Application.Comments.Queries.GetReplies;

public sealed class GetRepliesHandler(
    ICommentRepository commentRepository,
    ICommentReadRepository readRepository)
{
    public async Task<CursorPagedResult<CommentDto, ReplyCursor>> HandleAsync(
        GetRepliesQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, string[]>();

        if (query.ParentCommentId <= 0)
        {
            errors["parentCommentId"] =
                ["Parent comment ID must be positive."];
        }

        if (query.Cursor is not null &&
            (query.Cursor.Id <= 0 ||
             query.Cursor.CreatedAt.Kind != DateTimeKind.Utc))
        {
            errors["cursor"] = ["Reply cursor is invalid."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        if (!await commentRepository.ExistsAsync(
                query.ParentCommentId,
                cancellationToken))
        {
            throw new NotFoundException(
                $"Comment {query.ParentCommentId} was not found.");
        }

        return await readRepository.GetRepliesAsync(
            query,
            cancellationToken);
    }
}
