using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetCommentById;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Application.Common.Exceptions;
using Comments.Application.Common.Models;
using HotChocolate;

namespace Comments.Api.GraphQL;

public sealed class CommentsQuery
{
    [GraphQLName("comments")]
    public Task<PagedResult<CommentDto>> GetCommentsAsync(
        [Service] GetCommentsHandler handler,
        CancellationToken cancellationToken,
        int page = 1,
        CommentSortField sortBy = CommentSortField.CreatedAt,
        SortDirection sortDirection = SortDirection.Desc)
    {
        var query = new GetCommentsQuery(
            page,
            sortBy,
            sortDirection);

        return handler.HandleAsync(
            query,
            cancellationToken);
    }

    [GraphQLName("comment")]
    public Task<CommentDto> GetCommentAsync(
        long id,
        [Service] GetCommentByIdHandler handler,
        CancellationToken cancellationToken)
    {
        return handler.HandleAsync(
            id,
            cancellationToken);
    }

    [GraphQLName("replies")]
    public Task<CursorPagedResult<CommentDto, ReplyCursor>> GetRepliesAsync(
        long parentCommentId,
        [Service] GetRepliesHandler handler,
        CancellationToken cancellationToken,
        DateTimeOffset? cursorCreatedAt = null,
        long? cursorId = null)
    {
        if (cursorCreatedAt.HasValue != cursorId.HasValue)
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["cursor"] =
                    [
                        "Both cursorCreatedAt and cursorId must be provided."
                    ]
                });
        }

        ReplyCursor? cursor = null;

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            cursor = new ReplyCursor(
                cursorCreatedAt.Value.UtcDateTime,
                cursorId.Value);
        }

        return handler.HandleAsync(
            new GetRepliesQuery(parentCommentId, cursor),
            cancellationToken);
    }
}
