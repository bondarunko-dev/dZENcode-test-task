using Comments.Domain.Entities;
using Comments.Infrastructure.Persistence;
using Comments.IntegrationTests.Fixtures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Comments.IntegrationTests.Persistence;

public sealed class DatabaseConstraintTests(
    SqlServerFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(
        "UPDATE dbo.Comments SET UserName = N'';",
        "CK_Comments_UserName_NotEmpty")]
    [InlineData(
        "UPDATE dbo.Comments SET Email = N'';",
        "CK_Comments_Email_NotEmpty")]
    [InlineData(
        "UPDATE dbo.Comments SET Text = N'';",
        "CK_Comments_Text_NotEmpty")]
    [InlineData(
        "UPDATE dbo.Comments SET ParentCommentId = Id;",
        "CK_Comments_ParentCommentId")]
    public async Task Comment_InvalidData_ShouldViolateConstraint(
        string sql,
        string constraintName)
    {
        await using var context = CreateDbContext();

        await CreateCommentAsync(context);

        await AssertConstraintViolationAsync(
            context,
            sql,
            constraintName);

        await using var readContext = CreateDbContext();

        var comment = await readContext.Comments
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal("TestUser", comment.UserName);
        Assert.Equal("test@example.com", comment.Email);
        Assert.Equal("Test comment", comment.Text);
        Assert.Null(comment.ParentCommentId);
    }

    [Theory]
    [InlineData(
        "UPDATE dbo.Attachments SET OriginalSize = -1;",
        "CK_Attachments_OriginalSize")]
    [InlineData(
        "UPDATE dbo.Attachments SET Status = 255;",
        "CK_Attachments_Status")]
    [InlineData(
        "UPDATE dbo.Attachments SET ProcessingAttempts = -1;",
        "CK_Attachments_ProcessingAttempts")]
    [InlineData(
        "UPDATE dbo.Attachments SET Status = 1;",
        "CK_Attachments_ProcessingStartedAt")]
    [InlineData(
        "UPDATE dbo.Attachments SET Status = 2;",
        "CK_Attachments_ProcessedData")]
    [InlineData(
        "UPDATE dbo.Attachments SET Status = 4, ErrorMessage = N'Temporary error';",
        "CK_Attachments_NextAttemptAt")]
    [InlineData(
        "UPDATE dbo.Attachments SET Status = 3;",
        "CK_Attachments_ErrorMessage")]
    public async Task Attachment_InvalidData_ShouldViolateConstraint(
        string sql,
        string constraintName)
    {
        await using var context = CreateDbContext();

        var comment = await CreateCommentAsync(context);

        var attachment = Attachment.Create(
            comment,
            "image.png",
            "image/png",
            "original/image.png",
            2048L,
            UtcNow);

        context.Attachments.Add(attachment);

        await context.SaveChangesAsync();

        await AssertConstraintViolationAsync(
            context,
            sql,
            constraintName);

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Attachments
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(2048L, persisted.OriginalSize);
        Assert.Equal(0, (int)persisted.Status);
        Assert.Equal(0, persisted.ProcessingAttempts);
        Assert.Null(persisted.ErrorMessage);
        Assert.Null(persisted.NextAttemptAt);
        Assert.Null(persisted.ProcessingStartedAt);
        Assert.Null(persisted.ProcessedAt);
    }

    private static async Task<Comment> CreateCommentAsync(
        CommentsDbContext context)
    {
        var comment = Comment.Create(
            "TestUser",
            "test@example.com",
            null,
            "Test comment",
            UtcNow);

        context.Comments.Add(comment);

        await context.SaveChangesAsync();

        return comment;
    }

    private static async Task AssertConstraintViolationAsync(
        CommentsDbContext context,
        string sql,
        string constraintName)
    {
        var exception = await Assert.ThrowsAsync<SqlException>(
            () => context.Database.ExecuteSqlRawAsync(sql));

        Assert.Equal(547, exception.Number);

        Assert.Contains(
            constraintName,
            exception.Message);
    }
}
