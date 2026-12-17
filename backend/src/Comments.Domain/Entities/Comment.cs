using Comments.Domain.Common;
using Comments.Domain.Events;
using Comments.Domain.Exceptions;

namespace Comments.Domain.Entities;

public sealed class Comment : Entity
{
    public const int MaxUserNameLength = 100;
    public const int MaxEmailLength = 255;
    public const int MaxHomePageLength = 2048;

    private readonly List<Comment> _replies = new();

    private bool _createdEventRegistered;

    public long? ParentCommentId { get; private set; }

    public string UserName { get; private set; } = null!;

    public string Email { get; private set; } = null!;

    public string? HomePage { get; private set; }

    public string Text { get; private set; } = null!;

    public Comment? ParentComment { get; private set; }

    public Attachment? Attachment { get; private set; }

    public IReadOnlyCollection<Comment> Replies =>
        _replies.AsReadOnly();

    private Comment()
    {
    }

    public static Comment Create(
        string userName,
        string email,
        string? homePage,
        string text,
        DateTime utcNow,
        long? parentCommentId = null)
    {
        EnsureUtc(utcNow);

        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new DomainException(
                "User name is required.");
        }

        userName = userName.Trim();

        if (userName.Length > MaxUserNameLength)
        {
            throw new DomainException(
                "User name is too long.");
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException(
                "Email is required.");
        }

        email = email.Trim();

        if (email.Length > MaxEmailLength)
        {
            throw new DomainException(
                "Email is too long.");
        }

        homePage = string.IsNullOrWhiteSpace(homePage)
            ? null
            : homePage.Trim();

        if (homePage is not null &&
            homePage.Length > MaxHomePageLength)
        {
            throw new DomainException(
                "Home page URL is too long.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DomainException(
                "Comment text is required.");
        }

        if (parentCommentId is <= 0)
        {
            throw new DomainException(
                "Invalid parent comment ID.");
        }

        return new Comment
        {
            UserName = userName,
            Email = email,
            HomePage = homePage,
            Text = text,
            ParentCommentId = parentCommentId,
            CreatedAt = utcNow
        };
    }

    public void RegisterCreated()
    {
        if (Id <= 0)
        {
            throw new DomainException(
                "Cannot register creation event before assigning comment ID.");
        }

        if (_createdEventRegistered)
        {
            throw new DomainException(
                "Comment creation event has already been registered.");
        }

        RaiseDomainEvent(
            new CommentCreatedDomainEvent(
                Guid.NewGuid(),
                CreatedAt,
                Id,
                ParentCommentId));

        _createdEventRegistered = true;
    }
}
