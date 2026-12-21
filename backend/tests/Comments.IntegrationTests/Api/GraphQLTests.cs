using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Comments.Api.GraphQL;
using Comments.Api.Security;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Queries.GetCommentById;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Domain.Entities;
using Comments.Infrastructure.Persistence;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.IntegrationTests.Api;

public sealed class GraphQLTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);

    private const string CommentsQuery = """
        query GetComments($page: Int!) {
            comments(page: $page) {
                page
                pageSize
                totalCount
                totalPages
                hasNextPage
                hasPreviousPage
                items {
                    id
                    parentCommentId
                    userName
                    hasReplies
                }
            }
        }
        """;

    private const string RepliesQuery = """
        query GetReplies(
            $parentId: Long!
            $cursorCreatedAt: DateTime
            $cursorId: Long
        ) {
            replies(
                parentCommentId: $parentId
                cursorCreatedAt: $cursorCreatedAt
                cursorId: $cursorId
            ) {
                items {
                    id
                    parentCommentId
                    createdAt
                    hasReplies
                }
                hasMore
                nextCursor {
                    id
                    createdAt
                }
            }
        }
        """;

    [Fact]
    public async Task GetComments_EmptyDatabase_ReturnsEmptyPage()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var data = await ExecuteAsync(
            client,
            CommentsQuery,
            new { page = 1 });

        var result = data.GetProperty("comments");

        Assert.Empty(result.GetProperty("items").EnumerateArray());
        Assert.Equal(0L, result.GetProperty("totalCount").GetInt64());
        Assert.Equal(25, result.GetProperty("pageSize").GetInt32());
        Assert.False(result.GetProperty("hasNextPage").GetBoolean());
    }

    [Fact]
    public async Task GetComments_ReturnsOnlyRootComments()
    {
        var root = CreateComment("RootUser");

        await SaveCommentsAsync(root);

        await SaveCommentsAsync(
            CreateComment("ReplyUser", parentId: root.Id));

        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var data = await ExecuteAsync(
            client,
            CommentsQuery,
            new { page = 1 });

        var result = data.GetProperty("comments");

        var item = Assert.Single(
            result.GetProperty("items").EnumerateArray());

        Assert.Equal(root.Id, item.GetProperty("id").GetInt64());
        Assert.True(item.GetProperty("hasReplies").GetBoolean());
        Assert.Equal(JsonValueKind.Null,
            item.GetProperty("parentCommentId").ValueKind);

        Assert.Equal(1L, result.GetProperty("totalCount").GetInt64());
    }

    [Theory]
    [InlineData("CREATED_AT", "ASC")]
    [InlineData("CREATED_AT", "DESC")]
    [InlineData("USER_NAME", "ASC")]
    [InlineData("USER_NAME", "DESC")]
    [InlineData("EMAIL", "ASC")]
    [InlineData("EMAIL", "DESC")]
    public async Task GetComments_ReturnsExpectedSortOrder(
        string sortBy,
        string direction)
    {
        var alice = CreateComment(
            "Alice", "m@example.com", UtcNow.AddSeconds(2));

        var bob = CreateComment(
            "Bob", "z@example.com", UtcNow);

        var charlie = CreateComment(
            "Charlie", "a@example.com", UtcNow.AddSeconds(1));

        await SaveCommentsAsync(alice, bob, charlie);

        var ascending = sortBy switch
        {
            "CREATED_AT" => new[] { bob.Id, charlie.Id, alice.Id },
            "USER_NAME" => new[] { alice.Id, bob.Id, charlie.Id },
            "EMAIL" => new[] { charlie.Id, alice.Id, bob.Id },
            _ => throw new ArgumentException("Unknown sort field.")
        };

        var expected = direction == "ASC"
            ? ascending
            : ascending.Reverse().ToArray();

        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        const string query = """
            query GetSortedComments(
                $sortBy: CommentSortField!
                $direction: SortDirection!
            ) {
                comments(
                    sortBy: $sortBy
                    sortDirection: $direction
                ) {
                    items {
                        id
                    }
                }
            }
            """;

        var data = await ExecuteAsync(
            client,
            query,
            new { sortBy, direction });

        Assert.Equal(
            expected,
            GetIds(data.GetProperty("comments")));
    }

    [Fact]
    public async Task GetComments_PaginatesWithoutDuplicates()
    {
        var comments = Enumerable.Range(1, 30)
            .Select(i => CreateComment(
                $"User{i:D2}",
                createdAt: UtcNow.AddSeconds(i)))
            .ToArray();

        await SaveCommentsAsync(comments);

        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var first = (await ExecuteAsync(
            client, CommentsQuery, new { page = 1 }))
            .GetProperty("comments");

        var second = (await ExecuteAsync(
            client, CommentsQuery, new { page = 2 }))
            .GetProperty("comments");

        Assert.Equal(25, first.GetProperty("items").GetArrayLength());
        Assert.Equal(5, second.GetProperty("items").GetArrayLength());

        Assert.Equal(30L, first.GetProperty("totalCount").GetInt64());
        Assert.Equal(2L, first.GetProperty("totalPages").GetInt64());

        Assert.True(first.GetProperty("hasNextPage").GetBoolean());
        Assert.False(second.GetProperty("hasNextPage").GetBoolean());
        Assert.True(second.GetProperty("hasPreviousPage").GetBoolean());

        Assert.Equal(
            comments.Reverse().Select(x => x.Id).ToArray(),
            GetIds(first).Concat(GetIds(second)).ToArray());
    }

    [Fact]
    public async Task GetCommentById_ReturnsCommentAndAttachment()
    {
        await using var context = CreateDbContext();

        var comment = CreateComment("AttachmentUser");

        context.Comments.Add(comment);
        await context.SaveChangesAsync();

        var attachment = Attachment.Create(
            comment,
            "test.png",
            "image/png",
            "originals/test.png",
            10,
            UtcNow);

        context.Attachments.Add(attachment);
        await context.SaveChangesAsync();

        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        const string query = """
            query GetComment($id: Long!) {
                comment(id: $id) {
                    id
                    userName
                    email
                    text
                    attachment {
                        id
                        fileName
                        contentType
                        originalSize
                        status
                    }
                }
            }
            """;

        var data = await ExecuteAsync(
            client, query, new { id = comment.Id });

        var result = data.GetProperty("comment");
        var file = result.GetProperty("attachment");

        Assert.Equal(comment.Id, result.GetProperty("id").GetInt64());
        Assert.Equal("AttachmentUser",
            result.GetProperty("userName").GetString());

        Assert.Equal(attachment.Id, file.GetProperty("id").GetInt64());
        Assert.Equal("test.png", file.GetProperty("fileName").GetString());
        Assert.Equal("image/png", file.GetProperty("contentType").GetString());
        Assert.Equal(10L, file.GetProperty("originalSize").GetInt64());
        Assert.Equal("Pending", file.GetProperty("status").GetString());
    }

    [Fact]
    public async Task GetReplies_ReturnsOnlyDirectChildren()
    {
        var root = CreateComment("Root");

        await SaveCommentsAsync(root);

        var reply = CreateComment("Reply", parentId: root.Id);

        await SaveCommentsAsync(reply);

        var nested = CreateComment(
            "Nested", parentId: reply.Id);

        await SaveCommentsAsync(nested);

        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var first = (await ExecuteAsync(
            client, RepliesQuery, new { parentId = root.Id }))
            .GetProperty("replies");

        var second = (await ExecuteAsync(
            client, RepliesQuery, new { parentId = reply.Id }))
            .GetProperty("replies");

        Assert.Equal(new[] { reply.Id }, GetIds(first));
        Assert.Equal(new[] { nested.Id }, GetIds(second));

        Assert.False(first.GetProperty("hasMore").GetBoolean());

        Assert.Equal(JsonValueKind.Null,
            first.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task GetReplies_PreservesCursorPrecisionAndPagination()
    {
        var root = CreateComment("Root");

        await SaveCommentsAsync(root);

        var replies = Enumerable.Range(1, 60)
            .Select(i => CreateComment(
                $"Reply{i:D2}",
                createdAt: UtcNow.AddTicks(1234567 + i),
                parentId: root.Id))
            .ToArray();

        await SaveCommentsAsync(replies);

        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var actualIds = new List<long>();

        string? cursorCreatedAt = null;
        long? cursorId = null;

        for (var page = 1; page <= 3; page++)
        {
            var data = await ExecuteAsync(
                client,
                RepliesQuery,
                new
                {
                    parentId = root.Id,
                    cursorCreatedAt,
                    cursorId
                });

            var result = data.GetProperty("replies");

            Assert.Equal(
                page == 3 ? 10 : 25,
                result.GetProperty("items").GetArrayLength());

            actualIds.AddRange(GetIds(result));

            var hasMore = result.GetProperty("hasMore").GetBoolean();
            var cursor = result.GetProperty("nextCursor");

            Assert.Equal(page < 3, hasMore);

            if (hasMore)
            {
                cursorCreatedAt = cursor.GetProperty("createdAt").GetString();
                cursorId = cursor.GetProperty("id").GetInt64();
            }
            else
            {
                Assert.Equal(JsonValueKind.Null, cursor.ValueKind);
            }
        }

        Assert.Equal(
            replies.Select(x => x.Id).ToArray(),
            actualIds.ToArray());

        Assert.Equal(60, actualIds.Distinct().Count());
    }

    [Fact]
    public async Task MultipleResolvers_UseIndependentDbContexts()
    {
        var root = CreateComment("Root");

        await SaveCommentsAsync(root);

        var reply = CreateComment("Reply", parentId: root.Id);

        await SaveCommentsAsync(reply);

        var contexts = new ConcurrentBag<CommentsDbContext>();

        await using var app = await CreateApplicationAsync(contexts);
        using var client = app.GetTestClient();

        const string query = """
            query MultipleResolvers($id: Long!) {
                comments {
                    items {
                        id
                    }
                }
                comment(id: $id) {
                    id
                }
                replies(parentCommentId: $id) {
                    items {
                        id
                    }
                }
            }
            """;

        var data = await ExecuteAsync(
            client, query, new { id = root.Id });

        Assert.Equal(
            new[] { root.Id },
            GetIds(data.GetProperty("comments")));

        Assert.Equal(
            root.Id,
            data.GetProperty("comment").GetProperty("id").GetInt64());

        Assert.Equal(
            new[] { reply.Id },
            GetIds(data.GetProperty("replies")));

        Assert.Equal(3, contexts.Distinct().Count());
    }

    [Theory]
    [InlineData(
        "query { comments(page: 0) { totalCount } }",
        "VALIDATION_ERROR")]
    [InlineData(
        "query { comment(id: -1) { id } }",
        "VALIDATION_ERROR")]
    [InlineData(
        "query { comment(id: 9223372036854775807) { id } }",
        "NOT_FOUND")]
    [InlineData(
        "query { replies(parentCommentId: 1, cursorId: 2) { hasMore } }",
        "VALIDATION_ERROR")]
    [InlineData(
        "query { replies(parentCommentId: 9223372036854775807) { hasMore } }",
        "NOT_FOUND")]
    public async Task InvalidQuery_ReturnsExpectedErrorCode(
        string query,
        string expectedCode)
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.PostAsJsonAsync(
            "/graphql", new { query });

        var body = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(body);

        var error = Assert.Single(
            document.RootElement
                .GetProperty("errors").EnumerateArray());

        Assert.Equal(
            expectedCode,
            error.GetProperty("extensions")
                .GetProperty("code").GetString());
    }

    [Fact]
    public async Task ExcessiveQueryCost_IsRejectedBeforeDatabaseAccess()
    {
        var contexts = new ConcurrentBag<CommentsDbContext>();

        await using var app = await CreateApplicationAsync(contexts);
        using var client = app.GetTestClient();

        var selections = Enumerable.Range(1, 20)
            .Select(i =>
                $"page{i}: comments(page: {i}) {{ items {{ id }} }}");

        var query = "query { " +
            string.Join(" ", selections) + " }";

        using var response = await client.PostAsJsonAsync(
            "/graphql", new { query });

        var body = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(body);

        Assert.Contains(
            document.RootElement
                .GetProperty("errors").EnumerateArray(),
            error => error.GetProperty("message")
                .GetString()!
                .Contains("cost", StringComparison.OrdinalIgnoreCase));

        Assert.Empty(contexts);
    }

    private async Task<WebApplication> CreateApplicationAsync(
        ConcurrentBag<CommentsDbContext>? resolvedContexts = null)
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:CaptchaPermitLimit"] = "20",
                ["RateLimiting:CommentWritePermitLimit"] = "10",
                ["RateLimiting:CommentReadPermitLimit"] = "120",
                ["RateLimiting:WindowSeconds"] = "60",
                ["RateLimiting:SegmentsPerWindow"] = "6"
            });

        builder.Services.AddSingleton<TimeProvider>(
            TimeProvider.System);

        builder.Services.AddScoped<CommentsDbContext>(_ =>
        {
            var context = CreateDbContext();

            resolvedContexts?.Add(context);

            return context;
        });

        builder.Services.AddScoped<
            ICommentReadRepository,
            CommentReadRepository>();

        builder.Services.AddScoped<
            ICommentRepository,
            CommentRepository>();

        builder.Services.AddScoped<GetCommentsHandler>();
        builder.Services.AddScoped<GetCommentByIdHandler>();
        builder.Services.AddScoped<GetRepliesHandler>();

        builder.Services.AddApplicationRateLimiting(
            builder.Configuration);

        builder.AddCommentsGraphQL();

        var app = builder.Build();

        app.UseRouting();
        app.UseRateLimiter();

        app.MapCommentsGraphQL();

        try
        {
            await app.StartAsync();

            return app;
        }
        catch
        {
            await app.DisposeAsync();

            throw;
        }
    }

    private static async Task<JsonElement> ExecuteAsync(
        HttpClient client,
        string query,
        object? variables = null)
    {
        using var response = await client.PostAsJsonAsync(
            "/graphql", new { query, variables });

        var body = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode, body);

        using var document = JsonDocument.Parse(body);

        Assert.False(
            document.RootElement.TryGetProperty("errors", out _),
            body);

        return document.RootElement
            .GetProperty("data").Clone();
    }

    private static long[] GetIds(JsonElement result)
    {
        return result.GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt64())
            .ToArray();
    }

    private async Task SaveCommentsAsync(params Comment[] comments)
    {
        await using var context = CreateDbContext();

        context.Comments.AddRange(comments);

        await context.SaveChangesAsync();
    }

    private static Comment CreateComment(
        string userName,
        string email = "test@example.com",
        DateTime? createdAt = null,
        long? parentId = null)
    {
        return Comment.Create(
            userName,
            email,
            null,
            "GraphQL integration test",
            createdAt ?? UtcNow,
            parentId);
    }
}
