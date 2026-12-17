using Comments.Domain.Entities;
using Comments.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class CommentPersistenceTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Database_ShouldBeCreated()
    {
        await using var context = CreateDbContext();

        Assert.True(await context.Database.CanConnectAsync());

        Assert.Equal(
            "CommentsIntegrationTests",
            context.Database.GetDbConnection().Database);
    }

    [Fact]
    public async Task Database_ShouldHaveNoPendingMigrations()
    {
        await using var context = CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        var pendingMigrations =
            await context.Database.GetPendingMigrationsAsync();

        Assert.NotEmpty(appliedMigrations);
        Assert.Empty(pendingMigrations);
    }

    [Fact]
    public async Task Comment_ShouldBePersisted()
    {
        long commentId;

        await using (var context = CreateDbContext())
        {
            var comment = Comment.Create(
                "TestUser",
                "test@example.com",
                "https://example.com",
                "Integration test comment",
                UtcNow);

            context.Comments.Add(comment);

            await context.SaveChangesAsync();

            commentId = comment.Id;
        }

        await using var readContext = CreateDbContext();

        var persistedComment = await readContext.Comments
            .AsNoTracking()
            .SingleAsync(x => x.Id == commentId);

        Assert.Equal(commentId, persistedComment.Id);
        Assert.Equal("TestUser", persistedComment.UserName);
        Assert.Equal("test@example.com", persistedComment.Email);
        Assert.Equal("https://example.com", persistedComment.HomePage);
        Assert.Equal("Integration test comment", persistedComment.Text);
        Assert.Equal(UtcNow, persistedComment.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, persistedComment.CreatedAt.Kind);
        Assert.Null(persistedComment.ParentCommentId);
    }

    [Fact]
    public async Task Comment_ShouldGenerateIdentity()
    {
        await using var context = CreateDbContext();

        var first = Comment.Create(
            "FirstUser",
            "first@example.com",
            null,
            "First comment",
            UtcNow);

        var second = Comment.Create(
            "SecondUser",
            "second@example.com",
            null,
            "Second comment",
            UtcNow);

        Assert.Equal(0L, first.Id);
        Assert.Equal(0L, second.Id);

        context.Comments.AddRange(first, second);

        await context.SaveChangesAsync();

        Assert.True(first.Id > 0);
        Assert.True(second.Id > 0);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task Database_ShouldBeEmptyBeforeEachTest()
    {
        await using var context = CreateDbContext();

        Assert.False(await context.Comments.AnyAsync());
        Assert.False(await context.Attachments.AnyAsync());
        Assert.False(await context.OutboxMessages.AnyAsync());

        var comment = Comment.Create(
            "IsolationUser",
            "isolation@example.com",
            null,
            "Database isolation test",
            UtcNow);

        context.Comments.Add(comment);

        await context.SaveChangesAsync();

        Assert.Equal(1, await context.Comments.CountAsync());

        await Fixture.ResetDatabaseAsync();

        await using var readContext = CreateDbContext();

        Assert.False(await readContext.Comments.AnyAsync());

        var appliedMigrations =
            await readContext.Database.GetAppliedMigrationsAsync();

        Assert.NotEmpty(appliedMigrations);
    }
}
