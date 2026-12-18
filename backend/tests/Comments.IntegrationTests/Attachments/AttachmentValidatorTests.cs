using System.Text;
using Comments.Application.Attachments.Models;
using Comments.Application.Attachments.Validation;
using Comments.Application.Common.Exceptions;
using Comments.Infrastructure.Attachments.Validation;
using ImageMagick;

namespace Comments.IntegrationTests.Attachments;

public sealed class AttachmentValidatorTests
{
    private readonly AttachmentValidator _validator = new();

    [Theory]
    [InlineData("image.jpg", "image/jpeg", MagickFormat.Jpeg)]
    [InlineData("image.jpeg", "image/jpeg", MagickFormat.Jpeg)]
    [InlineData("image.png", "image/png", MagickFormat.Png)]
    [InlineData("image.gif", "image/gif", MagickFormat.Gif)]
    public async Task ValidateContentAsync_ValidImage_ReturnsMetadata(
        string fileName,
        string contentType,
        MagickFormat format)
    {
        var bytes = TestImageFactory.Create(640, 480, format);

        using var stream = new MemoryStream(bytes);

        var upload = new AttachmentUpload(
            fileName,
            contentType,
            stream.Length,
            stream);

        var result = await _validator.ValidateContentAsync(upload);

        Assert.Equal(fileName, result.FileName);
        Assert.Equal(contentType, result.ContentType);
        Assert.Equal(bytes.LongLength, result.Length);
        Assert.Equal<int?>(640, result.Width);
        Assert.Equal<int?>(480, result.Height);
        Assert.Equal(0L, stream.Position);
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/octet-stream")]
    public async Task ValidateContentAsync_ValidText_ReturnsMetadata(
        string contentType)
    {
        var bytes = Encoding.UTF8.GetBytes(
            "First line\nSecond line\tUTF-8: \u041f\u0440\u0438\u0432\u0435\u0442");

        using var stream = new MemoryStream(bytes);

        var upload = new AttachmentUpload(
            "document.txt",
            contentType,
            stream.Length,
            stream);

        var result = await _validator.ValidateContentAsync(upload);

        Assert.Equal("document.txt", result.FileName);
        Assert.Equal("text/plain", result.ContentType);
        Assert.Equal(".txt", result.Extension);
        Assert.Equal(bytes.LongLength, result.Length);
        Assert.Null(result.Width);
        Assert.Null(result.Height);
    }

    [Fact]
    public async Task ValidateContentAsync_MaximumTextSize_IsAccepted()
    {
        var bytes = Encoding.UTF8.GetBytes(
            new string('A', (int)AttachmentLimits.MaxTextSize));

        using var stream = new MemoryStream(bytes);

        var result = await _validator.ValidateContentAsync(
            new AttachmentUpload(
                "document.txt",
                "text/plain",
                stream.Length,
                stream));

        Assert.Equal(AttachmentLimits.MaxTextSize, result.Length);
    }

    [Theory]
    [InlineData("document.exe", "application/octet-stream")]
    [InlineData("document.pdf", "application/pdf")]
    [InlineData("../document.txt", "text/plain")]
    [InlineData("folder\\document.txt", "text/plain")]
    [InlineData("document.txt", "image/png")]
    [InlineData("document.png", "image/jpeg")]
    public void ValidateMetadata_InvalidMetadata_ThrowsValidationException(
        string fileName,
        string contentType)
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var upload = new AttachmentUpload(
            fileName,
            contentType,
            stream.Length,
            stream);

        var exception = Assert.Throws<ValidationException>(
            () => _validator.ValidateMetadata(upload));

        Assert.Contains("attachment", exception.Errors.Keys);
    }

    [Theory]
    [InlineData("file.txt", "text/plain", 102401L)]
    [InlineData("image.jpg", "image/jpeg", 10485761L)]
    public void ValidateMetadata_FileTooLarge_IsRejected(
        string fileName,
        string contentType,
        long length)
    {
        using var stream = new MemoryStream();

        var upload = new AttachmentUpload(
            fileName,
            contentType,
            length,
            stream);

        Assert.Throws<ValidationException>(
            () => _validator.ValidateMetadata(upload));
    }

    [Fact]
    public void ValidateMetadata_EmptyFile_IsRejected()
    {
        using var stream = new MemoryStream();

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            0,
            stream);

        Assert.Throws<ValidationException>(
            () => _validator.ValidateMetadata(upload));
    }

    [Fact]
    public void ValidateMetadata_LengthMismatch_IsRejected()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            100,
            stream);

        Assert.Throws<ValidationException>(
            () => _validator.ValidateMetadata(upload));
    }

    [Fact]
    public async Task ValidateContentAsync_FakeImage_IsRejected()
    {
        using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes("This is not an image."));

        var upload = new AttachmentUpload(
            "fake.jpg",
            "image/jpeg",
            stream.Length,
            stream);

        await Assert.ThrowsAsync<ValidationException>(
            () => _validator.ValidateContentAsync(upload));
    }

    [Fact]
    public async Task ValidateContentAsync_ActualFormatMismatch_IsRejected()
    {
        var bytes = TestImageFactory.Create(
            100,
            100,
            MagickFormat.Png);

        using var stream = new MemoryStream(bytes);

        var upload = new AttachmentUpload(
            "image.jpg",
            "image/jpeg",
            stream.Length,
            stream);

        await Assert.ThrowsAsync<ValidationException>(
            () => _validator.ValidateContentAsync(upload));
    }

    [Fact]
    public async Task ValidateContentAsync_InvalidUtf8_IsRejected()
    {
        using var stream = new MemoryStream([0xFF, 0xFE, 0xFF]);

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            stream.Length,
            stream);

        await Assert.ThrowsAsync<ValidationException>(
            () => _validator.ValidateContentAsync(upload));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("\r\n\t")]
    [InlineData("Invalid\u0000text")]
    public async Task ValidateContentAsync_InvalidText_IsRejected(
        string text)
    {
        using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes(text));

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            stream.Length,
            stream);

        await Assert.ThrowsAsync<ValidationException>(
            () => _validator.ValidateContentAsync(upload));
    }

    [Fact]
    public async Task ValidateContentAsync_RestoresStreamPosition()
    {
        using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes("Valid document"));

        stream.Position = 3;

        var upload = new AttachmentUpload(
            "document.txt",
            "text/plain",
            stream.Length,
            stream);

        await _validator.ValidateContentAsync(upload);

        Assert.Equal(3L, stream.Position);
    }
}
