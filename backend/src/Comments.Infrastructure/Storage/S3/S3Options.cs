namespace Comments.Infrastructure.Storage.S3;

public sealed class S3Options
{
    public const string SectionName = "S3";

    public string ServiceUrl { get; set; } = string.Empty;

    public string BucketName { get; set; } =
        "comments-attachments";

    public string Region { get; set; } = "us-east-1";

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public bool ForcePathStyle { get; set; } = true;

    public int TimeoutSeconds { get; set; } = 30;

    public int MaxErrorRetry { get; set; } = 2;
}
