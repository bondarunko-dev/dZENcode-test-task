namespace Comments.Api.Contracts.Comments;

public sealed class CreateCommentFormRequest
{
    public string UserName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? HomePage { get; set; }

    public string Text { get; set; } = string.Empty;

    public long? ParentCommentId { get; set; }

    public Guid CaptchaId { get; set; }

    public string? CaptchaAnswer { get; set; }

    public IFormFile? Attachment { get; set; }
}
