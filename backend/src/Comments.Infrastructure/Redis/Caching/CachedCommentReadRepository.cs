using Comments.Domain.Enums;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Application.Common.Models;
using Comments.Infrastructure.Persistence.Repositories;

namespace Comments.Infrastructure.Redis.Caching;

public sealed class CachedCommentReadRepository(
    CommentReadRepository repository,
    RedisCommentPageCache cache)
    : ICommentReadRepository
{
    private const int MaxCachedPage = 5;

    public Task<CommentDto?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        return repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public async Task<PagedResult<CommentDto>> GetRootCommentsAsync(
        GetCommentsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.Page < 1 ||
            query.Page > MaxCachedPage ||
            !Enum.IsDefined(query.SortBy) ||
            !Enum.IsDefined(query.SortDirection))
        {
            return await repository.GetRootCommentsAsync(
                query,
                cancellationToken);
        }

        var generation = await cache.GetGenerationAsync(
            cancellationToken);

        if (generation is null)
        {
            return await repository.GetRootCommentsAsync(
                query,
                cancellationToken);
        }

        var cachedPage = await cache.GetPageAsync(
            generation,
            query,
            cancellationToken);

        if (cachedPage is not null)
        {
            return cachedPage;
        }

        var page = await repository.GetRootCommentsAsync(
            query,
            cancellationToken);

        if (CanCache(page))
        {
            await cache.StorePageAsync(
                generation,
                query,
                page,
                cancellationToken);
        }

        return page;
    }

    public Task<CursorPagedResult<CommentDto, ReplyCursor>> GetRepliesAsync(
        GetRepliesQuery query,
        CancellationToken cancellationToken = default)
    {
        return repository.GetRepliesAsync(
            query,
            cancellationToken);
    }

    private static bool CanCache(
        PagedResult<CommentDto> page)
    {
        return page.Items.All(comment =>
            comment.Attachment is null ||
            IsTerminalStatus(comment.Attachment.Status));
    }

    private static bool IsTerminalStatus(string status)
    {
        return status is
            nameof(AttachmentStatus.Ready) or
            nameof(AttachmentStatus.Failed);
    }
}
