using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Common.Models;
using Comments.Domain.Entities;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests.Persistence;

public sealed class CommentReadRepositoryTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetRootCommentsAsync_ShouldReturnPaginatedRoots()
    {
        await using var context = CreateDbContext();

        var roots = Enumerable.Range(1, 30)
            .Select(i => CreateComment(
                $"User{i:D3}",
                $"user{i:D3}@example.com"))
            .ToArray();

        context.Comments.AddRange(roots);

        await context.SaveChangesAsync();

        var root = roots[0];

        context.Comments.Add(
            CreateComment(
                "ReplyUser",
                "reply@example.com",
                root.Id));

        await context.SaveChangesAsync();

        var repository = new CommentReadRepository(context);

        var firstPage = await repository.GetRootCommentsAsync(
            new GetCommentsQuery());

        var secondPage = await repository.GetRootCommentsAsync(
            new GetCommentsQuery(Page: 2));

        var thirdPage = await repository.GetRootCommentsAsync(
            new GetCommentsQuery(Page: 3));

        Assert.Equal(25, firstPage.Items.Count);
        Assert.Equal(5, secondPage.Items.Count);
        Assert.Empty(thirdPage.Items);

        Assert.Equal(30L, firstPage.TotalCount);
        Assert.Equal(2L, firstPage.TotalPages);

        Assert.True(firstPage.HasNextPage);
        Assert.False(firstPage.HasPreviousPage);

        Assert.False(secondPage.HasNextPage);
        Assert.True(secondPage.HasPreviousPage);

        var allItems = firstPage.Items
            .Concat(secondPage.Items)
            .ToArray();

        Assert.Equal(
            30,
            allItems.Select(x => x.Id).Distinct().Count());

        Assert.All(
            allItems,
            item => Assert.Null(item.ParentCommentId));

        Assert.True(
            Assert.Single(allItems, x => x.Id == root.Id)
                .HasReplies);
    }

    [Theory]
    [InlineData(CommentSortField.CreatedAt, SortDirection.Asc)]
    [InlineData(CommentSortField.CreatedAt, SortDirection.Desc)]
    [InlineData(CommentSortField.UserName, SortDirection.Asc)]
    [InlineData(CommentSortField.UserName, SortDirection.Desc)]
    [InlineData(CommentSortField.Email, SortDirection.Asc)]
    [InlineData(CommentSortField.Email, SortDirection.Desc)]
    public async Task GetRootCommentsAsync_ShouldSortDeterministically(
        CommentSortField sortField,
        SortDirection direction)
    {
        await using var context = CreateDbContext();

        var first = CreateComment("Charlie", "a@example.com");
        var second = CreateComment("Alice", "c@example.com");
        var third = CreateComment("Alice", "c@example.com");
        var fourth = CreateComment("Bob", "b@example.com");

        var comments = new[] { first, second, third, fourth };

        context.Comments.AddRange(comments);

        await context.SaveChangesAsync();

        var repository = new CommentReadRepository(context);

        var result = await repository.GetRootCommentsAsync(
            new GetCommentsQuery(
                SortBy: sortField,
                SortDirection: direction));

        var ordered = sortField switch
        {
            CommentSortField.CreatedAt =>
                comments.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id),

            CommentSortField.UserName =>
                comments.OrderBy(x => x.UserName).ThenBy(x => x.Id),

            CommentSortField.Email =>
                comments.OrderBy(x => x.Email).ThenBy(x => x.Id),

            _ => throw new ArgumentOutOfRangeException(nameof(sortField))
        };

        IEnumerable<long> expectedIds = ordered.Select(x => x.Id);

        if (direction == SortDirection.Desc)
        {
            expectedIds = expectedIds.Reverse();
        }

        Assert.Equal(
            expectedIds.ToArray(),
            result.Items.Select(x => x.Id).ToArray());
    }

    [Fact]
    public async Task GetByIdAsync_ShouldProjectAttachment()
    {
        await using var context = CreateDbContext();

        var comment = CreateComment(
            "TestUser",
            "test@example.com");

        var attachment = Attachment.Create(
            comment,
            "image.png",
            "image/png",
            "original/image.png",
            2048L,
            UtcNow);

        context.Comments.Add(comment);
        context.Attachments.Add(attachment);

        await context.SaveChangesAsync();

        var repository = new CommentReadRepository(context);

        var result = await repository.GetByIdAsync(comment.Id);

        Assert.NotNull(result);
        Assert.NotNull(result.Attachment);

        Assert.Equal(attachment.Id, result.Attachment.Id);
        Assert.Equal("image.png", result.Attachment.FileName);
        Assert.Equal("image/png", result.Attachment.ContentType);
        Assert.Equal(2048L, result.Attachment.OriginalSize);
        Assert.Null(result.Attachment.ProcessedSize);
        Assert.Equal("Pending", result.Attachment.Status);

        Assert.False(result.HasReplies);
    }

    private static Comment CreateComment(
        string userName,
        string email,
        long? parentCommentId = null)
    {
        return Comment.Create(
            userName,
            email,
            null,
            "Read repository integration test",
            UtcNow,
            parentCommentId);
    }
}
