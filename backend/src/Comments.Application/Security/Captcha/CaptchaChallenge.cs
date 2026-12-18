namespace Comments.Application.Security.Captcha;

public sealed record CaptchaChallenge(
    Guid Id,
    string ImageBase64,
    int ExpiresInSeconds);
