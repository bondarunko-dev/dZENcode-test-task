using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Comments.Application.Abstractions.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Comments.Infrastructure.Storage.S3;

public static class S3DependencyInjection
{
    public static IServiceCollection AddS3Infrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<S3Options>()
            .Bind(configuration.GetSection(S3Options.SectionName))
            .Validate(
                options =>
                    !string.IsNullOrWhiteSpace(options.BucketName) &&
                    !string.IsNullOrWhiteSpace(options.Region),
                "S3 bucket name and region are required.")
            .Validate(
                options =>
                    string.IsNullOrWhiteSpace(options.ServiceUrl) ||
                    IsValidServiceUrl(options.ServiceUrl),
                "S3 service URL is invalid.")
            .Validate(
                options =>
                    string.IsNullOrWhiteSpace(options.AccessKey) ==
                    string.IsNullOrWhiteSpace(options.SecretKey),
                "Both S3 access key and secret key must be provided.")
            .Validate(
                options =>
                    string.IsNullOrWhiteSpace(options.ServiceUrl) ||
                    !string.IsNullOrWhiteSpace(options.AccessKey),
                "Explicit credentials are required for custom S3 endpoints.")
            .Validate(
                options =>
                    options.TimeoutSeconds > 0 &&
                    options.MaxErrorRetry >= 0,
                "S3 timeout or retry configuration is invalid.")
            .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(serviceProvider =>
        {
            var options = serviceProvider
                .GetRequiredService<IOptions<S3Options>>()
                .Value;

            var clientConfig = new AmazonS3Config
            {
                ForcePathStyle = options.ForcePathStyle,
                Timeout = TimeSpan.FromSeconds(
                    options.TimeoutSeconds),
                MaxErrorRetry = options.MaxErrorRetry
            };

            if (!string.IsNullOrWhiteSpace(options.ServiceUrl))
            {
                clientConfig.ServiceURL = options.ServiceUrl;
                clientConfig.AuthenticationRegion = options.Region;
            }
            else
            {
                clientConfig.RegionEndpoint =
                    RegionEndpoint.GetBySystemName(options.Region);
            }

            if (!string.IsNullOrWhiteSpace(options.AccessKey))
            {
                var credentials = new BasicAWSCredentials(
                    options.AccessKey,
                    options.SecretKey);

                return new AmazonS3Client(
                    credentials,
                    clientConfig);
            }

            return new AmazonS3Client(clientConfig);
        });

        services.AddSingleton<IFileStorage, S3FileStorage>();

        return services;
    }

    private static bool IsValidServiceUrl(string value)
    {
        return Uri.TryCreate(
                   value,
                   UriKind.Absolute,
                   out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp ||
                uri.Scheme == Uri.UriSchemeHttps) &&
               !string.IsNullOrWhiteSpace(uri.Host) &&
               string.IsNullOrEmpty(uri.UserInfo) &&
               string.IsNullOrEmpty(uri.Query) &&
               string.IsNullOrEmpty(uri.Fragment);
    }
}
