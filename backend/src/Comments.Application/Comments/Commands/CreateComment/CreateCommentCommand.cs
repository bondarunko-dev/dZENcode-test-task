namespace Comments.Application.Comments.Commands.CreateComment;

public sealed record CreateCommentCommand(
    string UserName,
    string Email,
    string? HomePage,
    string Text,
    long? ParentCommentId = null);
