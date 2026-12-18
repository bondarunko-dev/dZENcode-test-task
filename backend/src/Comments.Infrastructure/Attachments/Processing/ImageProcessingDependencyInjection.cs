using Comments.Application.Attachments.Processing;
using Comments.Application.Attachments.Validation;
using ImageMagick;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.Infrastructure.Attachments.Processing;

public static class ImageProcessingDependencyInjection
{
    public static IServiceCollection AddImageProcessing(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ResourceLimits.Memory = 256UL * 1024 * 1024;
        ResourceLimits.MaxMemoryRequest = 128UL * 1024 * 1024;
        ResourceLimits.Disk = 512UL * 1024 * 1024;
        ResourceLimits.Width = AttachmentLimits.MaxImageWidth;
        ResourceLimits.Height = AttachmentLimits.MaxImageHeight;
        ResourceLimits.ListLength = AttachmentLimits.MaxGifFrames;
        ResourceLimits.Thread = 2;

        services.AddOptions<ImageProcessingOptions>()
            .Bind(configuration.GetSection(ImageProcessingOptions.SectionName))
            .Validate(
                options => options.JpegQuality is >= 1 and <= 100,
                "JPEG quality must be between 1 and 100.")
            .ValidateOnStart();

        services.AddSingleton<IImageProcessor, MagickImageProcessor>();

        return services;
    }
}
