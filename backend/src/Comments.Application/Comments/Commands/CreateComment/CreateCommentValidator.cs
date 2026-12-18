using System.Net.Mail;
using Comments.Application.Common.Exceptions;
using Comments.Application.Security.Xhtml;
using Comments.Domain.Entities;

namespace Comments.Application.Comments.Commands.CreateComment;

public sealed class CreateCommentValidator
{
    public const int MaxTextLength = XhtmlValidator.MaxTextLength;

    public void Validate(CreateCommentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var errors = new Dictionary<string, string[]>();

        var userName = command.UserName?.Trim();
        var email = command.Email?.Trim();
        var homePage = command.HomePage?.Trim();

        if (string.IsNullOrWhiteSpace(userName))
        {
            errors["userName"] = ["User name is required."];
        }
        else if (userName.Length > Comment.MaxUserNameLength)
        {
            errors["userName"] =
                [$"User name must not exceed {Comment.MaxUserNameLength} characters."];
        }
        else if (!userName.All(IsAsciiLetterOrDigit))
        {
            errors["userName"] =
                ["User name may contain only Latin letters and digits."];
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            errors["email"] = ["Email is required."];
        }
        else if (email.Length > Comment.MaxEmailLength)
        {
            errors["email"] =
                [$"Email must not exceed {Comment.MaxEmailLength} characters."];
        }
        else if (!MailAddress.TryCreate(email, out var address) ||
                 !string.Equals(
                     address.Address,
                     email,
                     StringComparison.Ordinal))
        {
            errors["email"] = ["Email address is invalid."];
        }

        if (!string.IsNullOrWhiteSpace(homePage))
        {
            if (homePage.Length > Comment.MaxHomePageLength)
            {
                errors["homePage"] =
                    [$"Home page must not exceed {Comment.MaxHomePageLength} characters."];
            }
            else if (!Uri.TryCreate(
                         homePage,
                         UriKind.Absolute,
                         out var uri) ||
                     (uri.Scheme != Uri.UriSchemeHttp &&
                      uri.Scheme != Uri.UriSchemeHttps) ||
                     string.IsNullOrWhiteSpace(uri.Host) ||
                     !string.IsNullOrEmpty(uri.UserInfo))
            {
                errors["homePage"] =
                    ["Home page must be a valid HTTP or HTTPS URL."];
            }
        }

        if (string.IsNullOrWhiteSpace(command.Text))
        {
            errors["text"] = ["Comment text is required."];
        }
        else if (command.Text.Length > MaxTextLength)
        {
            errors["text"] =
                [$"Comment text must not exceed {MaxTextLength} characters."];
        }

        else
        {
            var xhtmlError =
                XhtmlValidator.GetValidationError(command.Text);

            if (xhtmlError is not null)
            {
                errors["text"] = [xhtmlError];
            }
        }

        if (command.ParentCommentId is <= 0)
        {
            errors["parentCommentId"] =
                ["Parent comment ID must be positive."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    private static bool IsAsciiLetterOrDigit(char value)
    {
        return value is >= 'a' and <= 'z'
            or >= 'A' and <= 'Z'
            or >= '0' and <= '9';
    }
}
