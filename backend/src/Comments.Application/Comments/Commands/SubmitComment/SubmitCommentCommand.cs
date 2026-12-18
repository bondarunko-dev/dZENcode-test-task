using Comments.Application.Comments.Commands.CreateComment;

namespace Comments.Application.Comments.Commands.SubmitComment;

public sealed record SubmitCommentCommand(
    CreateCommentCommand Comment,
    Guid CaptchaId,
    string? CaptchaAnswer);
