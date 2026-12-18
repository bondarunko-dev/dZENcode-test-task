using Comments.Infrastructure.Attachments.Processing;
using ImageMagick;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace Comments.IntegrationTests.Attachments;

public sealed class MagickImageProcessorTests
{
    private readonly MagickImageProcessor _processor =
        new(Options.Create(new ImageProcessingOptions()));

    [Theory]
    [InlineData(1920, 1080, 320, 180)]
    [InlineData(1080, 1920, 135, 240)]
    [InlineData(800, 800, 240, 240)]
    [InlineData(640, 480, 320, 240)]
    [InlineData(100, 100, 100, 100)]
    [InlineData(320, 240, 320, 240)]
    public void Process_PreservesAspectRatioWithoutUpscaling(
        int width,
        int height,
        int expectedWidth,
        int expectedHeight)
    {
        var bytes = TestImageFactory.Create(
            width,
            height,
            MagickFormat.Png);

        using var stream = new MemoryStream(bytes);

        var result = _processor.Process(
            stream,
            "image/png");

        Assert.Equal(expectedWidth, result.Width);
        Assert.Equal(expectedHeight, result.Height);
        Assert.Equal(1, result.FrameCount);
        Assert.NotEmpty(result.Content);

        using var data = SKData.CreateCopy(result.Content);
        using var codec = SKCodec.Create(data);

        Assert.NotNull(codec);
        Assert.Equal(expectedWidth, codec.Info.Width);
        Assert.Equal(expectedHeight, codec.Info.Height);
    }

    [Theory]
    [InlineData(
        MagickFormat.Jpeg,
        "image/jpeg",
        ".jpg",
        SKEncodedImageFormat.Jpeg)]
    [InlineData(
        MagickFormat.Png,
        "image/png",
        ".png",
        SKEncodedImageFormat.Png)]
    [InlineData(
        MagickFormat.Gif,
        "image/gif",
        ".gif",
        SKEncodedImageFormat.Gif)]
    public void Process_PreservesImageFormat(
        MagickFormat format,
        string contentType,
        string extension,
        SKEncodedImageFormat expectedFormat)
    {
        var bytes = TestImageFactory.Create(
            640,
            480,
            format);

        using var stream = new MemoryStream(bytes);

        var result = _processor.Process(
            stream,
            contentType);

        Assert.Equal(contentType, result.ContentType);
        Assert.Equal(extension, result.Extension);
        Assert.Equal(320, result.Width);
        Assert.Equal(240, result.Height);
        Assert.True(result.Length > 0);

        using var data = SKData.CreateCopy(result.Content);
        using var codec = SKCodec.Create(data);

        Assert.NotNull(codec);
        Assert.Equal(expectedFormat, codec.EncodedFormat);
    }

    [Fact]
    public void Process_PngTransparency_IsPreserved()
    {
        var bytes = TestImageFactory.Create(
            640,
            480,
            MagickFormat.Png,
            transparent: true);

        using var stream = new MemoryStream(bytes);

        var result = _processor.Process(
            stream,
            "image/png");

        using var bitmap = SKBitmap.Decode(result.Content);

        Assert.NotNull(bitmap);
        Assert.Equal(320, bitmap.Width);
        Assert.Equal(240, bitmap.Height);
        Assert.Equal((byte)0, bitmap.GetPixel(0, 0).Alpha);
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("image/svg+xml")]
    [InlineData("application/octet-stream")]
    public void Process_UnsupportedContentType_IsRejected(
        string contentType)
    {
        using var stream = new MemoryStream([1, 2, 3]);

        Assert.Throws<NotSupportedException>(() =>
            _processor.Process(stream, contentType));
    }

    [Fact]
    public void Process_CancelledOperation_Throws()
    {
        using var source = new CancellationTokenSource();

        source.Cancel();

        using var stream = new MemoryStream();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            _processor.Process(
                stream,
                "image/png",
                source.Token));
    }
}
