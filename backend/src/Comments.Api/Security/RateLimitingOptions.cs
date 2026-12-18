namespace Comments.Api.Security;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public int CaptchaPermitLimit { get; init; } = 20;

    public int CommentWritePermitLimit { get; init; } = 10;

    public int CommentReadPermitLimit { get; init; } = 120;

    public int WindowSeconds { get; init; } = 60;

    public int SegmentsPerWindow { get; init; } = 6;
}
