using System.Text.Json;
using Comments.Application.Abstractions.Caching;
using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Common.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Comments.Infrastructure.Redis.Caching;

public sealed class RedisCommentPageCache(
    IConnectionMultiplexer connection,
    IOptions<RedisOptions> options,
    ILogger<RedisCommentPageCache> logger)
    : ICommentListCacheInvalidator
{
    private const string GenerationKey =
        "comments:cache:v1:generation";

    private const int MaxPayloadBytes = 512 * 1024;

    private static readonly TimeSpan PageLifetime =
        TimeSpan.FromSeconds(30);

    private static readonly TimeSpan OperationTimeout =
        TimeSpan.FromMilliseconds(500);

    private readonly IDatabase database =
        connection.GetDatabase(options.Value.Database);

    public async Task<string?> GetGenerationAsync(
        CancellationToken cancellationToken)
    {
        if (!connection.IsConnected)
        {
            return null;
        }

        try
        {
            var existing = await database
                .StringGetAsync(GenerationKey)
                .WaitAsync(OperationTimeout, cancellationToken);

            if (!existing.IsNullOrEmpty)
            {
                return existing.ToString();
            }

            var generation = Guid.NewGuid().ToString("N");

            var created = await database
                .StringSetAsync(
                    GenerationKey,
                    generation,
                    when: When.NotExists)
                .WaitAsync(OperationTimeout, cancellationToken);

            if (created)
            {
                return generation;
            }

            existing = await database
                .StringGetAsync(GenerationKey)
                .WaitAsync(OperationTimeout, cancellationToken);

            return existing.IsNullOrEmpty
                ? null
                : existing.ToString();
        }
        catch (Exception exception)
            when (exception is RedisException or TimeoutException)
        {
            logger.LogWarning(
                exception,
                "Unable to obtain comment cache generation.");

            return null;
        }
    }

    public async Task<PagedResult<CommentDto>?> GetPageAsync(
        string generation,
        GetCommentsQuery query,
        CancellationToken cancellationToken)
    {
        try
        {
            var key = BuildPageKey(generation, query);

            var value = await database
                .StringGetAsync(key)
                .WaitAsync(OperationTimeout, cancellationToken);

            if (value.IsNullOrEmpty)
            {
                return null;
            }

            return JsonSerializer.Deserialize<PagedResult<CommentDto>>(
                value.ToString());
        }
        catch (Exception exception)
            when (exception is RedisException
                or TimeoutException
                or JsonException)
        {
            logger.LogWarning(
                exception,
                "Unable to read cached comments page.");

            return null;
        }
    }

    public async Task StorePageAsync(
        string generation,
        GetCommentsQuery query,
        PagedResult<CommentDto> page,
        CancellationToken cancellationToken)
    {
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(page);

            if (payload.Length > MaxPayloadBytes)
            {
                return;
            }

            var key = BuildPageKey(generation, query);

            await database
                .StringSetAsync(
                    key,
                    payload,
                    expiry: PageLifetime)
                .WaitAsync(OperationTimeout, cancellationToken);
        }
        catch (Exception exception)
            when (exception is RedisException
                or TimeoutException
                or JsonException)
        {
            logger.LogWarning(
                exception,
                "Unable to cache comments page.");
        }
    }

    public async Task InvalidateAsync()
    {
        try
        {
            var generation = Guid.NewGuid().ToString("N");

            await database
                .StringSetAsync(GenerationKey, generation)
                .WaitAsync(OperationTimeout);
        }
        catch (Exception exception)
            when (exception is RedisException or TimeoutException)
        {
            logger.LogWarning(
                exception,
                "Unable to invalidate comment page cache.");
        }
    }

    private static string BuildPageKey(
        string generation,
        GetCommentsQuery query)
    {
        return FormattableString.Invariant(
            $"comments:cache:v1:page:{generation}:{query.Page}:{GetCommentsQuery.PageSize}:{query.SortBy}:{query.SortDirection}");
    }
}
