namespace Comments.Application.Comments.Models;

public sealed record CommentDto(
    long Id,
    long? ParentCommentId,
    string UserName,
    string Email,
    string? HomePage,
    string Text,
    DateTime CreatedAt,
    bool HasReplies,
    AttachmentDto? Attachment);
