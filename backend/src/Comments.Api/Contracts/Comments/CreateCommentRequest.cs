namespace Comments.Api.Contracts.Comments;

public sealed record CreateCommentRequest(
    string UserName,
    string Email,
    string? HomePage,
    string Text,
    long? ParentCommentId = null,
    Guid CaptchaId = default,
    string? CaptchaAnswer = null);
