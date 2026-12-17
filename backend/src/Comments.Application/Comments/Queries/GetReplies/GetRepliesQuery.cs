using Comments.Application.Comments.Models;

namespace Comments.Application.Comments.Queries.GetReplies;

public sealed record GetRepliesQuery(
    long ParentCommentId,
    ReplyCursor? Cursor = null)
{
    public const int PageSize = 25;
}
