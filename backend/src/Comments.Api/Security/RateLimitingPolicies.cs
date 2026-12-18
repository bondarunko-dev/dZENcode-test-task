namespace Comments.Api.Security;

public static class RateLimitingPolicies
{
    public const string Captcha = "captcha";

    public const string CommentWrite = "comment-write";

    public const string CommentRead = "comment-read";
}
