using Comments.Application.Security.Captcha;

namespace Comments.Application.Abstractions.Security;

public interface ICaptchaService
{
    Task<CaptchaChallenge> GenerateAsync(
        CancellationToken cancellationToken = default);

    Task<bool> VerifyAsync(
        Guid id,
        string? answer,
        CancellationToken cancellationToken = default);
}
