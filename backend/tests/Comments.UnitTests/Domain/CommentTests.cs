using Comments.Domain.Entities;
using Comments.Domain.Exceptions;

namespace Comments.UnitTests.Domain;

public sealed class CommentTests
{
    private static readonly DateTime UtcNow =
        new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_ValidData_ReturnsComment()
    {
        // Arrange
        const string userName = "Developer";
        const string email = "developer@example.com";
        const string homePage = "https://example.com";
        const string text = "Test comment.";

        // Act
        var comment = Comment.Create(
            userName,
            email,
            homePage,
            text,
            UtcNow);

        // Assert
        Assert.Equal(0L, comment.Id);
        Assert.Equal(userName, comment.UserName);
        Assert.Equal(email, comment.Email);
        Assert.Equal(homePage, comment.HomePage);
        Assert.Equal(text, comment.Text);

        Assert.Equal(UtcNow, comment.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, comment.CreatedAt.Kind);

        Assert.Null(comment.ParentCommentId);
        Assert.Null(comment.ParentComment);
        Assert.Null(comment.Attachment);

        Assert.Empty(comment.Replies);
        Assert.Empty(comment.DomainEvents);
    }

    [Fact]
    public void Create_WithParentId_ReturnsReply()
    {
        // Arrange
        const long parentCommentId = 100;

        // Act
        var comment = Comment.Create(
            "Developer",
            "developer@example.com",
            null,
            "Test reply.",
            UtcNow,
            parentCommentId);

        // Assert
        Assert.Equal(parentCommentId, comment.ParentCommentId);
        Assert.Null(comment.ParentComment);
        Assert.Empty(comment.Replies);
    }

    [Fact]
    public void Create_WithWhitespace_TrimsMetadata()
    {
        // Act
        var comment = Comment.Create(
            "  Developer  ",
            "  developer@example.com  ",
            "  https://example.com  ",
            "  Test comment.  ",
            UtcNow);

        // Assert
        Assert.Equal("Developer", comment.UserName);
        Assert.Equal("developer@example.com", comment.Email);
        Assert.Equal("https://example.com", comment.HomePage);
        Assert.Equal("  Test comment.  ", comment.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyHomePage_SetsNull(string? homePage)
    {
        // Act
        var comment = Comment.Create(
            "Developer",
            "developer@example.com",
            homePage,
            "Test comment.",
            UtcNow);

        // Assert
        Assert.Null(comment.HomePage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidUserName_ThrowsDomainException(
        string? userName)
    {
        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                userName!,
                "developer@example.com",
                null,
                "Test comment.",
                UtcNow));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidEmail_ThrowsDomainException(
        string? email)
    {
        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                "Developer",
                email!,
                null,
                "Test comment.",
                UtcNow));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidText_ThrowsDomainException(
        string? text)
    {
        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                "Developer",
                "developer@example.com",
                null,
                text!,
                UtcNow));
    }

    [Fact]
    public void Create_TooLongUserName_ThrowsDomainException()
    {
        // Arrange
        var userName = new string(
            'a',
            Comment.MaxUserNameLength + 1);

        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                userName,
                "developer@example.com",
                null,
                "Test comment.",
                UtcNow));
    }

    [Fact]
    public void Create_TooLongEmail_ThrowsDomainException()
    {
        // Arrange
        var email = new string(
            'a',
            Comment.MaxEmailLength + 1);

        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                "Developer",
                email,
                null,
                "Test comment.",
                UtcNow));
    }

    [Fact]
    public void Create_TooLongHomePage_ThrowsDomainException()
    {
        // Arrange
        var homePage = new string(
            'a',
            Comment.MaxHomePageLength + 1);

        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                "Developer",
                "developer@example.com",
                homePage,
                "Test comment.",
                UtcNow));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(-100L)]
    public void Create_InvalidParentId_ThrowsDomainException(
        long parentCommentId)
    {
        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                "Developer",
                "developer@example.com",
                null,
                "Test comment.",
                UtcNow,
                parentCommentId));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Create_NonUtcDateTime_ThrowsDomainException(
        DateTimeKind dateTimeKind)
    {
        // Arrange
        var invalidDateTime = DateTime.SpecifyKind(
            UtcNow,
            dateTimeKind);

        // Act & Assert
        Assert.Throws<DomainException>(() =>
            Comment.Create(
                "Developer",
                "developer@example.com",
                null,
                "Test comment.",
                invalidDateTime));
    }

    [Fact]
    public void RegisterCreated_WithoutId_ThrowsDomainException()
    {
        // Arrange
        var comment = Comment.Create(
            "Developer",
            "developer@example.com",
            null,
            "Test comment.",
            UtcNow);

        // Act & Assert
        Assert.Throws<DomainException>(
            comment.RegisterCreated);

        Assert.Empty(comment.DomainEvents);
    }
}
