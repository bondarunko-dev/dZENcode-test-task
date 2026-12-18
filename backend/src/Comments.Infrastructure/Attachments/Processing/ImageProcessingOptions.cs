namespace Comments.Infrastructure.Attachments.Processing;

public sealed class ImageProcessingOptions
{
    public const string SectionName = "ImageProcessing";

    public int JpegQuality { get; set; } = 85;
}
