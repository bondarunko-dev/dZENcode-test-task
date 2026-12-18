using Comments.Application.Abstractions.Security;
using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.Comments.Models;
using Comments.Application.Common.Exceptions;

namespace Comments.Application.Comments.Commands.SubmitComment;

public sealed class SubmitCommentHandler(
    CreateCommentHandler createCommentHandler,
    CreateCommentValidator validator,
    ICaptchaService captchaService)
{
    public async Task<CommentDto> HandleAsync(
        SubmitCommentCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        validator.Validate(command.Comment);

        if (command.CaptchaId == Guid.Empty)
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["captchaId"] = ["CAPTCHA is required."]
                });
        }

        var isValid = await captchaService.VerifyAsync(
            command.CaptchaId,
            command.CaptchaAnswer,
            cancellationToken);

        if (!isValid)
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["captchaAnswer"] =
                    [
                        "CAPTCHA is invalid, expired or already used."
                    ]
                });
        }

        return await createCommentHandler.HandleAsync(
            command.Comment,
            cancellationToken);
    }
}
