namespace Comments.Application.Attachments.Processing;

public sealed record ProcessedImage(
    byte[] Content,
    string ContentType,
    string Extension,
    int Width,
    int Height,
    int FrameCount)
{
    public long Length => Content.LongLength;
}
