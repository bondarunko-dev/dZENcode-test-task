using Comments.Application.Comments.Queries.GetReplies;
using Comments.Domain.Entities;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests.Persistence;

public sealed class ReplyPaginationTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetRepliesAsync_ShouldPaginateWithoutDuplicates()
    {
        await using var context = CreateDbContext();

        var root = CreateComment();

        context.Comments.Add(root);

        await context.SaveChangesAsync();

        var replies = Enumerable.Range(1, 60)
            .Select(_ => CreateComment(root.Id))
            .ToArray();

        context.Comments.AddRange(replies);

        await context.SaveChangesAsync();

        var repository = new CommentReadRepository(context);

        var firstPage = await repository.GetRepliesAsync(
            new GetRepliesQuery(root.Id));

        Assert.Equal(25, firstPage.Items.Count);
        Assert.True(firstPage.HasMore);
        Assert.NotNull(firstPage.NextCursor);

        var secondPage = await repository.GetRepliesAsync(
            new GetRepliesQuery(root.Id, firstPage.NextCursor));

        Assert.Equal(25, secondPage.Items.Count);
        Assert.True(secondPage.HasMore);
        Assert.NotNull(secondPage.NextCursor);

        var thirdPage = await repository.GetRepliesAsync(
            new GetRepliesQuery(root.Id, secondPage.NextCursor));

        Assert.Equal(10, thirdPage.Items.Count);
        Assert.False(thirdPage.HasMore);
        Assert.Null(thirdPage.NextCursor);

        var actualIds = firstPage.Items
            .Concat(secondPage.Items)
            .Concat(thirdPage.Items)
            .Select(x => x.Id)
            .ToArray();

        var expectedIds = replies
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .ToArray();

        Assert.Equal(expectedIds, actualIds);
        Assert.Equal(60, actualIds.Distinct().Count());
    }

    [Fact]
    public async Task GetRepliesAsync_ShouldReturnOnlyDirectChildren()
    {
        await using var context = CreateDbContext();

        var firstRoot = CreateComment();
        var secondRoot = CreateComment();

        context.Comments.AddRange(firstRoot, secondRoot);

        await context.SaveChangesAsync();

        var firstReply = CreateComment(firstRoot.Id);
        var secondReply = CreateComment(secondRoot.Id);

        context.Comments.AddRange(firstReply, secondReply);

        await context.SaveChangesAsync();

        var nestedReply = CreateComment(firstReply.Id);

        context.Comments.Add(nestedReply);

        await context.SaveChangesAsync();

        var repository = new CommentReadRepository(context);

        var firstBranch = await repository.GetRepliesAsync(
            new GetRepliesQuery(firstRoot.Id));

        var secondBranch = await repository.GetRepliesAsync(
            new GetRepliesQuery(secondRoot.Id));

        var nestedBranch = await repository.GetRepliesAsync(
            new GetRepliesQuery(firstReply.Id));

        var emptyBranch = await repository.GetRepliesAsync(
            new GetRepliesQuery(nestedReply.Id));

        var firstItem = Assert.Single(firstBranch.Items);
        var secondItem = Assert.Single(secondBranch.Items);
        var nestedItem = Assert.Single(nestedBranch.Items);

        Assert.Equal(firstReply.Id, firstItem.Id);
        Assert.Equal(secondReply.Id, secondItem.Id);
        Assert.Equal(nestedReply.Id, nestedItem.Id);

        Assert.True(firstItem.HasReplies);
        Assert.False(secondItem.HasReplies);
        Assert.False(nestedItem.HasReplies);

        Assert.Empty(emptyBranch.Items);
        Assert.False(emptyBranch.HasMore);
        Assert.Null(emptyBranch.NextCursor);
    }

    private static Comment CreateComment(
        long? parentCommentId = null)
    {
        return Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Reply pagination integration test",
            UtcNow,
            parentCommentId);
    }
}
