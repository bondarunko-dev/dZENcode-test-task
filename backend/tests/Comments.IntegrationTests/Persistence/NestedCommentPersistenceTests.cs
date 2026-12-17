using Comments.Domain.Entities;
using Comments.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class NestedCommentPersistenceTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Reply_ShouldBePersisted()
    {
        long parentId;
        long replyId;

        await using (var context = CreateDbContext())
        {
            var parent = CreateComment("Parent");

            context.Comments.Add(parent);
            await context.SaveChangesAsync();

            parentId = parent.Id;

            var reply = CreateComment("Reply", parentId);

            context.Comments.Add(reply);
            await context.SaveChangesAsync();

            replyId = reply.Id;
        }

        await using var readContext = CreateDbContext();

        var persistedReply = await readContext.Comments
            .AsNoTracking()
            .Include(x => x.ParentComment)
            .SingleAsync(x => x.Id == replyId);

        Assert.Equal(parentId, persistedReply.ParentCommentId);
        Assert.NotNull(persistedReply.ParentComment);
        Assert.Equal(parentId, persistedReply.ParentComment.Id);
    }

    [Fact]
    public async Task Comment_ShouldLoadReplies()
    {
        long parentId;

        await using (var context = CreateDbContext())
        {
            var parent = CreateComment("Parent");

            context.Comments.Add(parent);
            await context.SaveChangesAsync();

            parentId = parent.Id;

            context.Comments.AddRange(
                CreateComment("FirstReply", parentId),
                CreateComment("SecondReply", parentId),
                CreateComment("ThirdReply", parentId));

            await context.SaveChangesAsync();
        }

        await using var readContext = CreateDbContext();

        var persistedParent = await readContext.Comments
            .AsNoTracking()
            .Include(x => x.Replies)
            .SingleAsync(x => x.Id == parentId);

        Assert.Equal(3, persistedParent.Replies.Count);

        Assert.All(
            persistedParent.Replies,
            reply => Assert.Equal(parentId, reply.ParentCommentId));
    }

    [Fact]
    public async Task Comment_ShouldSupportMultipleNestingLevels()
    {
        const int depth = 10;

        var commentIds = new List<long>();

        await using (var context = CreateDbContext())
        {
            long? parentId = null;

            for (var level = 0; level < depth; level++)
            {
                var comment = CreateComment(
                    $"Level{level}",
                    parentId);

                context.Comments.Add(comment);
                await context.SaveChangesAsync();

                commentIds.Add(comment.Id);
                parentId = comment.Id;
            }
        }

        await using var readContext = CreateDbContext();

        var comments = await readContext.Comments
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id);

        Assert.Equal(depth, comments.Count);

        Assert.Null(
            comments[commentIds[0]].ParentCommentId);

        for (var level = 1; level < depth; level++)
        {
            Assert.Equal(
                commentIds[level - 1],
                comments[commentIds[level]].ParentCommentId);
        }
    }

    [Fact]
    public async Task Reply_WithNonExistingParent_ShouldFail()
    {
        await using var context = CreateDbContext();

        var reply = CreateComment(
            "OrphanReply",
            long.MaxValue);

        context.Comments.Add(reply);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Parent_WithReplies_ShouldNotBeDeleted()
    {
        long parentId;

        await using (var context = CreateDbContext())
        {
            var parent = CreateComment("Parent");

            context.Comments.Add(parent);
            await context.SaveChangesAsync();

            parentId = parent.Id;

            context.Comments.Add(
                CreateComment("Reply", parentId));

            await context.SaveChangesAsync();
        }

        await using var deleteContext = CreateDbContext();

        var parentToDelete = await deleteContext.Comments
            .SingleAsync(x => x.Id == parentId);

        deleteContext.Comments.Remove(parentToDelete);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => deleteContext.SaveChangesAsync());

        await using var readContext = CreateDbContext();

        Assert.Equal(
            2,
            await readContext.Comments.CountAsync());
    }

    [Fact]
    public async Task ResetDatabase_ShouldRemoveNestedComments()
    {
        await using (var context = CreateDbContext())
        {
            var parent = CreateComment("Parent");

            context.Comments.Add(parent);
            await context.SaveChangesAsync();

            var reply = CreateComment("Reply", parent.Id);

            context.Comments.Add(reply);
            await context.SaveChangesAsync();

            context.Comments.Add(
                CreateComment("NestedReply", reply.Id));

            await context.SaveChangesAsync();

            Assert.Equal(
                3,
                await context.Comments.CountAsync());
        }

        await Fixture.ResetDatabaseAsync();

        await using var readContext = CreateDbContext();

        Assert.False(
            await readContext.Comments.AnyAsync());
    }

    private static Comment CreateComment(
        string userName,
        long? parentCommentId = null)
    {
        return Comment.Create(
            userName,
            $"{userName.ToLowerInvariant()}@example.com",
            null,
            $"Comment from {userName}",
            UtcNow,
            parentCommentId);
    }
}
