using Comments.Application.Attachments.Processing;
using Comments.Application.Attachments.Validation;
using ImageMagick;
using Microsoft.Extensions.Options;

namespace Comments.Infrastructure.Attachments.Processing;

public sealed class MagickImageProcessor(
    IOptions<ImageProcessingOptions> options) : IImageProcessor
{
    public ProcessedImage Process(
        Stream source,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        cancellationToken.ThrowIfCancellationRequested();

        var format = contentType switch
        {
            "image/jpeg" => MagickFormat.Jpeg,
            "image/png" => MagickFormat.Png,
            "image/gif" => MagickFormat.Gif,
            _ => throw new NotSupportedException(
                $"Unsupported image content type: {contentType}")
        };

        var settings = new MagickReadSettings
        {
            Format = format
        };

        using var images = new MagickImageCollection();

        images.Read(source, settings);

        cancellationToken.ThrowIfCancellationRequested();

        if (images.Count == 0)
        {
            throw new InvalidDataException("The image contains no frames.");
        }

        if (images.Count > AttachmentLimits.MaxGifFrames)
        {
            throw new InvalidDataException("The image contains too many frames.");
        }

        if (format != MagickFormat.Gif && images.Count != 1)
        {
            throw new InvalidDataException(
                "Multiple frames are supported only for GIF images.");
        }

        long decodedPixels = 0;

        foreach (var image in images)
        {
            if (image.Width == 0 ||
                image.Height == 0 ||
                image.Width > AttachmentLimits.MaxImageWidth ||
                image.Height > AttachmentLimits.MaxImageHeight)
            {
                throw new InvalidDataException(
                    "Image dimensions exceed the allowed limits.");
            }

            decodedPixels += (long)image.Width * image.Height;

            if (decodedPixels > AttachmentLimits.MaxDecodedPixels)
            {
                throw new InvalidDataException(
                    "Decoded image size exceeds the allowed limit.");
            }
        }

        if (format == MagickFormat.Gif)
        {
            images.Coalesce();
        }

        foreach (var image in images)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (format == MagickFormat.Jpeg)
            {
                image.AutoOrient();
                image.Quality = (uint)options.Value.JpegQuality;
            }

            if (image.Width > AttachmentLimits.ProcessedImageWidth ||
                image.Height > AttachmentLimits.ProcessedImageHeight)
            {
                image.Resize(
                    new MagickGeometry(
                        AttachmentLimits.ProcessedImageWidth,
                        AttachmentLimits.ProcessedImageHeight)
                    {
                        IgnoreAspectRatio = false
                    });
            }

            image.Page = new MagickGeometry(image.Width, image.Height);
            image.Strip();
            image.Format = format;
        }

        var width = checked((int)images[0].Width);
        var height = checked((int)images[0].Height);
        var frameCount = images.Count;

        cancellationToken.ThrowIfCancellationRequested();

        using var output = new MemoryStream();

        images.Write(output, format);

        cancellationToken.ThrowIfCancellationRequested();

        var extension = format switch
        {
            MagickFormat.Jpeg => ".jpg",
            MagickFormat.Png => ".png",
            MagickFormat.Gif => ".gif",
            _ => throw new NotSupportedException()
        };

        return new ProcessedImage(
            output.ToArray(),
            contentType,
            extension,
            width,
            height,
            frameCount);
    }
}
