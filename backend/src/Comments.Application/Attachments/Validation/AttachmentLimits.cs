namespace Comments.Application.Attachments.Validation;

public static class AttachmentLimits
{
    public const long MaxImageSize = 10 * 1024 * 1024;

    public const long MaxTextSize = 100 * 1024;

    public const int MaxImageWidth = 4096;

    public const int MaxImageHeight = 4096;

    public const int ProcessedImageWidth = 320;

    public const int ProcessedImageHeight = 240;

    public const int MaxFileNameLength = 255;

    public const int MaxGifFrames = 100;

    public const long MaxDecodedPixels = 64_000_000;
}
