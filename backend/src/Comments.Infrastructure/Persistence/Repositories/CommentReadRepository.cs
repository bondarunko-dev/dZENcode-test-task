using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Application.Common.Models;
using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Comments.Infrastructure.Persistence.Repositories;

public sealed class CommentReadRepository(
    CommentsDbContext dbContext) : ICommentReadRepository
{
    public Task<CommentDto?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.Id == id)
            .Select(CommentProjection.ToDto)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<PagedResult<CommentDto>> GetRootCommentsAsync(
        GetCommentsQuery query,
        CancellationToken cancellationToken = default)
    {
        var source = dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.ParentCommentId == null);

        var totalCount = await source.LongCountAsync(
            cancellationToken);

        var offset = checked(
            (query.Page - 1) * GetCommentsQuery.PageSize);

        var items = await ApplySorting(
                source,
                query.SortBy,
                query.SortDirection)
            .Skip(offset)
            .Take(GetCommentsQuery.PageSize)
            .Select(CommentProjection.ToDto)
            .ToListAsync(cancellationToken);

        return new PagedResult<CommentDto>(
            items,
            query.Page,
            GetCommentsQuery.PageSize,
            totalCount);
    }

    public async Task<CursorPagedResult<CommentDto, ReplyCursor>>
        GetRepliesAsync(
            GetRepliesQuery query,
            CancellationToken cancellationToken = default)
    {
        var source = dbContext.Comments
            .AsNoTracking()
            .Where(comment =>
                comment.ParentCommentId == query.ParentCommentId);

        if (query.Cursor is { } cursor)
        {
            var createdAt = cursor.CreatedAt;
            var id = cursor.Id;

            source = source.Where(comment =>
                comment.CreatedAt > createdAt ||
                (comment.CreatedAt == createdAt &&
                 comment.Id > id));
        }

        var items = await source
            .OrderBy(comment => comment.CreatedAt)
            .ThenBy(comment => comment.Id)
            .Take(GetRepliesQuery.PageSize + 1)
            .Select(CommentProjection.ToDto)
            .ToListAsync(cancellationToken);

        var hasMore = items.Count > GetRepliesQuery.PageSize;

        if (hasMore)
        {
            items.RemoveAt(items.Count - 1);
        }

        ReplyCursor? nextCursor = null;

        if (hasMore)
        {
            var lastItem = items[^1];

            nextCursor = new ReplyCursor(
                lastItem.CreatedAt,
                lastItem.Id);
        }

        return new CursorPagedResult<CommentDto, ReplyCursor>(
            items,
            hasMore,
            nextCursor);
    }

    private static IOrderedQueryable<Comment> ApplySorting(
        IQueryable<Comment> source,
        CommentSortField sortField,
        SortDirection sortDirection)
    {
        return (sortField, sortDirection) switch
        {
            (CommentSortField.CreatedAt, SortDirection.Asc) =>
                source
                    .OrderBy(comment => comment.CreatedAt)
                    .ThenBy(comment => comment.Id),

            (CommentSortField.CreatedAt, SortDirection.Desc) =>
                source
                    .OrderByDescending(comment => comment.CreatedAt)
                    .ThenByDescending(comment => comment.Id),

            (CommentSortField.UserName, SortDirection.Asc) =>
                source
                    .OrderBy(comment => comment.UserName)
                    .ThenBy(comment => comment.Id),

            (CommentSortField.UserName, SortDirection.Desc) =>
                source
                    .OrderByDescending(comment => comment.UserName)
                    .ThenByDescending(comment => comment.Id),

            (CommentSortField.Email, SortDirection.Asc) =>
                source
                    .OrderBy(comment => comment.Email)
                    .ThenBy(comment => comment.Id),

            (CommentSortField.Email, SortDirection.Desc) =>
                source
                    .OrderByDescending(comment => comment.Email)
                    .ThenByDescending(comment => comment.Id),

            _ => throw new ArgumentOutOfRangeException(
                nameof(sortField),
                "Unsupported sorting options.")
        };
    }
}
