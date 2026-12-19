using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Common.Models;
using Comments.Infrastructure.Redis;
using Comments.Infrastructure.Redis.Caching;
using Comments.IntegrationTests.Collections;
using Comments.IntegrationTests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Comments.IntegrationTests.Caching;

[Collection(RedisCollection.Name)]
public sealed class RedisCommentPageCacheTests : IAsyncLifetime
{
    private const int TestDatabase = 14;

    private const string GenerationKey =
        "comments:cache:v1:generation";

    private readonly IDatabase _database;
    private readonly RedisCommentPageCache _cache;

    public RedisCommentPageCacheTests(RedisFixture fixture)
    {
        _database = fixture.Connection.GetDatabase(TestDatabase);

        _cache = new RedisCommentPageCache(
            fixture.Connection,
            Options.Create(new RedisOptions
            {
                Database = TestDatabase
            }),
            NullLogger<RedisCommentPageCache>.Instance);
    }

    public async Task InitializeAsync()
    {
        await _database.KeyDeleteAsync(GenerationKey);
    }

    public async Task DisposeAsync()
    {
        await _database.KeyDeleteAsync(GenerationKey);
    }

    [Fact]
    public async Task GetGenerationAsync_ShouldInitializeGeneration()
    {
        var generation = await GetGenerationAsync();

        Assert.True(
            Guid.TryParseExact(generation, "N", out _));

        var existing = await GetGenerationAsync();

        Assert.Equal(generation, existing);
    }

    [Fact]
    public async Task GetGenerationAsync_ConcurrentInitialization_ShouldUseSameGeneration()
    {
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => GetGenerationAsync());

        var generations = await Task.WhenAll(tasks);

        Assert.All(
            generations,
            generation => Assert.Equal(generations[0], generation));
    }

    [Fact]
    public async Task GetPageAsync_ShouldReturnNullForMissingPage()
    {
        var generation = await GetGenerationAsync();

        var result = await _cache.GetPageAsync(
            generation,
            new GetCommentsQuery(),
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task StorePageAsync_ShouldPreservePageAndCommentData()
    {
        var generation = await GetGenerationAsync();
        var query = new GetCommentsQuery();
        var expected = CreatePage();

        await _cache.StorePageAsync(
            generation,
            query,
            expected,
            CancellationToken.None);

        var actual = Assert.IsType<PagedResult<CommentDto>>(
            await _cache.GetPageAsync(
                generation,
                query,
                CancellationToken.None));

        Assert.Equal(expected.Page, actual.Page);
        Assert.Equal(expected.PageSize, actual.PageSize);
        Assert.Equal(expected.TotalCount, actual.TotalCount);
        Assert.Equal(expected.TotalPages, actual.TotalPages);
        Assert.Equal(expected.HasNextPage, actual.HasNextPage);

        Assert.Equal(
            expected.Items[0],
            Assert.Single(actual.Items));
    }

    [Theory]
    [InlineData(2, CommentSortField.CreatedAt, SortDirection.Desc)]
    [InlineData(1, CommentSortField.CreatedAt, SortDirection.Asc)]
    [InlineData(1, CommentSortField.UserName, SortDirection.Desc)]
    [InlineData(1, CommentSortField.Email, SortDirection.Desc)]
    public async Task GetPageAsync_ShouldIsolatePageAndSorting(
        int page,
        CommentSortField sortBy,
        SortDirection sortDirection)
    {
        var generation = await GetGenerationAsync();

        await _cache.StorePageAsync(
            generation,
            new GetCommentsQuery(),
            CreatePage(),
            CancellationToken.None);

        var differentQuery = new GetCommentsQuery(
            page,
            sortBy,
            sortDirection);

        var result = await _cache.GetPageAsync(
            generation,
            differentQuery,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task InvalidateAsync_ShouldHidePreviousGenerationPages()
    {
        var oldGeneration = await GetGenerationAsync();
        var query = new GetCommentsQuery();

        await _cache.StorePageAsync(
            oldGeneration,
            query,
            CreatePage(),
            CancellationToken.None);

        await _cache.InvalidateAsync();

        var newGeneration = await GetGenerationAsync();

        Assert.NotEqual(oldGeneration, newGeneration);

        var result = await _cache.GetPageAsync(
            newGeneration,
            query,
            CancellationToken.None);

        Assert.Null(result);

        var oldPage = await _cache.GetPageAsync(
            oldGeneration,
            query,
            CancellationToken.None);

        Assert.NotNull(oldPage);
    }

    [Fact]
    public async Task StorePageAsync_OldGenerationAfterInvalidation_ShouldNotPolluteNewGeneration()
    {
        var oldGeneration = await GetGenerationAsync();
        var query = new GetCommentsQuery();

        await _cache.InvalidateAsync();

        var newGeneration = await GetGenerationAsync();

        await _cache.StorePageAsync(
            oldGeneration,
            query,
            CreatePage(),
            CancellationToken.None);

        var result = await _cache.GetPageAsync(
            newGeneration,
            query,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task StorePageAsync_ShouldSetExpiration()
    {
        var generation = await GetGenerationAsync();
        var query = new GetCommentsQuery();

        await _cache.StorePageAsync(
            generation,
            query,
            CreatePage(),
            CancellationToken.None);

        var ttl = await _database.KeyTimeToLiveAsync(
            BuildPageKey(generation, query));

        Assert.NotNull(ttl);

        Assert.InRange(
            ttl.GetValueOrDefault(),
            TimeSpan.FromMilliseconds(1),
            TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task GetPageAsync_InvalidPayload_ShouldReturnNull()
    {
        var generation = await GetGenerationAsync();
        var query = new GetCommentsQuery();

        await _database.StringSetAsync(
            BuildPageKey(generation, query),
            "invalid-json",
            expiry: TimeSpan.FromSeconds(30));

        var result = await _cache.GetPageAsync(
            generation,
            query,
            CancellationToken.None);

        Assert.Null(result);
    }

    private async Task<string> GetGenerationAsync()
    {
        var generation = await _cache.GetGenerationAsync(
            CancellationToken.None);

        Assert.NotNull(generation);

        return generation!;
    }

    private static PagedResult<CommentDto> CreatePage()
    {
        var attachment = new AttachmentDto(
            10,
            "image.jpg",
            "image/jpeg",
            1024,
            512,
            "Ready");

        var comment = new CommentDto(
            1,
            null,
            "Alice",
            "alice@example.com",
            "https://example.com",
            "Cached comment",
            new DateTime(
                2026, 12, 19, 10, 0, 0,
                DateTimeKind.Utc),
            true,
            attachment);

        return new PagedResult<CommentDto>(
            [comment],
            1,
            GetCommentsQuery.PageSize,
            35);
    }

    private static string BuildPageKey(
        string generation,
        GetCommentsQuery query)
    {
        return FormattableString.Invariant(
            $"comments:cache:v1:page:{generation}:{query.Page}:{GetCommentsQuery.PageSize}:{query.SortBy}:{query.SortDirection}");
    }
}
