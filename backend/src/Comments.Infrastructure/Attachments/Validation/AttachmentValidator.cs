using System.Text;
using Comments.Application.Attachments.Models;
using Comments.Application.Attachments.Validation;
using Comments.Application.Common.Exceptions;
using SkiaSharp;

namespace Comments.Infrastructure.Attachments.Validation;

public sealed class AttachmentValidator : IAttachmentValidator
{
    private static readonly UTF8Encoding StrictUtf8 =
        new(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true);

    public void ValidateMetadata(AttachmentUpload attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        ValidateFileName(attachment.FileName);

        var extension = GetExtension(attachment.FileName);
        var expectedContentType = GetContentType(extension);

        if (!string.Equals(
                attachment.ContentType,
                expectedContentType,
                StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(
                attachment.ContentType,
                "application/octet-stream",
                StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid(
                "File content type does not match its extension.");
        }

        if (attachment.Length <= 0)
        {
            throw Invalid("The attachment is empty.");
        }

        var maxSize = extension == ".txt"
            ? AttachmentLimits.MaxTextSize
            : AttachmentLimits.MaxImageSize;

        if (attachment.Length > maxSize)
        {
            throw Invalid(
                extension == ".txt"
                    ? "Text files must not exceed 100 KiB."
                    : "Images must not exceed 10 MiB.");
        }

        if (!attachment.Content.CanRead ||
            !attachment.Content.CanSeek)
        {
            throw Invalid(
                "The attachment stream must be readable and seekable.");
        }

        if (attachment.Content.Length != attachment.Length)
        {
            throw Invalid(
                "The actual file size does not match its declared size.");
        }
    }

    public async Task<ValidatedAttachment> ValidateContentAsync(
        AttachmentUpload attachment,
        CancellationToken cancellationToken = default)
    {
        ValidateMetadata(attachment);

        var extension = GetExtension(attachment.FileName);
        var contentType = GetContentType(extension);
        var originalPosition = attachment.Content.Position;

        try
        {
            attachment.Content.Position = 0;

            using var buffer = new MemoryStream(
                checked((int)attachment.Length));

            await attachment.Content.CopyToAsync(
                buffer,
                cancellationToken);

            if (buffer.Length != attachment.Length)
            {
                throw Invalid(
                    "The attachment size changed during validation.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var bytes = buffer.ToArray();

            if (extension == ".txt")
            {
                ValidateText(bytes);

                return new ValidatedAttachment(
                    attachment.FileName,
                    contentType,
                    extension,
                    attachment.Length,
                    null,
                    null);
            }

            var (width, height) = ValidateImage(
                bytes,
                extension,
                cancellationToken);

            return new ValidatedAttachment(
                attachment.FileName,
                contentType,
                extension,
                attachment.Length,
                width,
                height);
        }
        finally
        {
            attachment.Content.Position = originalPosition;
        }
    }

    private static void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Length > AttachmentLimits.MaxFileNameLength)
        {
            throw Invalid("Invalid attachment file name.");
        }

        if (fileName.Any(character =>
                char.IsControl(character) ||
                character is '/' or '\\' or ':' or
                    '*' or '?' or '"' or '<' or '>' or '|'))
        {
            throw Invalid(
                "The file name contains invalid characters.");
        }

        if (fileName is "." or ".." ||
            fileName.EndsWith(' ') ||
            fileName.EndsWith('.'))
        {
            throw Invalid("Invalid attachment file name.");
        }
    }

    private static string GetExtension(string fileName)
    {
        return Path.GetExtension(fileName)
            .ToLowerInvariant();
    }

    private static string GetContentType(string extension)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".txt" => "text/plain",

            _ => throw Invalid(
                "Only JPG, JPEG, PNG, GIF and TXT files are allowed.")
        };
    }

    private static void ValidateText(byte[] bytes)
    {
        string text;

        try
        {
            text = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw Invalid(
                "The text file must contain valid UTF-8.");
        }

        if (text.StartsWith('\uFEFF'))
        {
            text = text[1..];
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw Invalid(
                "The text file contains no visible content.");
        }

        foreach (var character in text)
        {
            if (char.IsControl(character) &&
                character is not '\r' and not '\n' and not '\t')
            {
                throw Invalid(
                    "The text file contains invalid control characters.");
            }
        }
    }

    private static (int Width, int Height) ValidateImage(
        byte[] bytes,
        string extension,
        CancellationToken cancellationToken)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);

        if (codec is null)
        {
            throw Invalid(
                "The file is not a supported image.");
        }

        var expectedFormat = extension switch
        {
            ".jpg" or ".jpeg" => SKEncodedImageFormat.Jpeg,
            ".png" => SKEncodedImageFormat.Png,
            ".gif" => SKEncodedImageFormat.Gif,

            _ => throw Invalid("Unsupported image format.")
        };

        if (codec.EncodedFormat != expectedFormat)
        {
            throw Invalid(
                "The actual image format does not match its extension.");
        }

        var width = codec.Info.Width;
        var height = codec.Info.Height;

        if (width <= 0 ||
            height <= 0 ||
            width > AttachmentLimits.MaxImageWidth ||
            height > AttachmentLimits.MaxImageHeight)
        {
            throw Invalid(
                "Image dimensions must not exceed 4096 x 4096 pixels.");
        }

        var frameCount = Math.Max(1, codec.FrameCount);

        if (frameCount > AttachmentLimits.MaxGifFrames)
        {
            throw Invalid(
                "Animated images must not exceed 100 frames.");
        }

        var decodedPixels =
            (long)width * height * frameCount;

        if (decodedPixels > AttachmentLimits.MaxDecodedPixels)
        {
            throw Invalid(
                "The image exceeds the decoded pixel limit.");
        }

        var imageInfo = new SKImageInfo(
            width,
            height,
            SKColorType.Rgba8888,
            SKAlphaType.Premul);

        using var bitmap = new SKBitmap(imageInfo);

        for (var frameIndex = 0;
             frameIndex < frameCount;
             frameIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = codec.GetPixels(
                imageInfo,
                bitmap.GetPixels(),
                new SKCodecOptions(frameIndex));

            if (result != SKCodecResult.Success)
            {
                throw Invalid(
                    "The image is corrupted or cannot be decoded.");
            }
        }

        return (width, height);
    }

    private static ValidationException Invalid(string message)
    {
        return new ValidationException(
            new Dictionary<string, string[]>
            {
                ["attachment"] = [message]
            });
    }
}
