using ImageMagick;

namespace Comments.IntegrationTests.Attachments;

internal static class TestImageFactory
{
    public static byte[] Create(
        int width,
        int height,
        MagickFormat format,
        bool transparent = false)
    {
        using var image = new MagickImage(
            transparent
                ? MagickColors.Transparent
                : MagickColors.Red,
            (uint)width,
            (uint)height);

        using var stream = new MemoryStream();

        image.Write(stream, format);

        return stream.ToArray();
    }
}
