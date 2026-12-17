using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Models;
using Comments.Application.Common.Exceptions;
using Comments.Application.Common.Models;

namespace Comments.Application.Comments.Queries.GetComments;

public sealed class GetCommentsHandler(
    ICommentReadRepository repository)
{
    public Task<PagedResult<CommentDto>> HandleAsync(
        GetCommentsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, string[]>();

        if (query.Page < 1 ||
            (long)(query.Page - 1) * GetCommentsQuery.PageSize > int.MaxValue)
        {
            errors["page"] = ["Page number is out of range."];
        }

        if (!Enum.IsDefined(query.SortBy))
        {
            errors["sortBy"] = ["Unsupported sort field."];
        }

        if (!Enum.IsDefined(query.SortDirection))
        {
            errors["sortDirection"] = ["Unsupported sort direction."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return repository.GetRootCommentsAsync(
            query,
            cancellationToken);
    }
}
