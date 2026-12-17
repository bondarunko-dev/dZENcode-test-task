using Comments.Application.Comments.Models;
using Comments.Application.Common.Models;

namespace Comments.Application.Comments.Queries.GetComments;

public sealed record GetCommentsQuery(
    int Page = 1,
    CommentSortField SortBy = CommentSortField.CreatedAt,
    SortDirection SortDirection = SortDirection.Desc)
{
    public const int PageSize = 25;
}
