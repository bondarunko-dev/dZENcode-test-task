using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Comments.Application.Abstractions.Storage;
using Comments.Application.Common.Exceptions;
using Microsoft.Extensions.Options;

namespace Comments.Infrastructure.Storage.S3;

public sealed class S3FileStorage(
    IAmazonS3 client,
    IOptions<S3Options> options) : IFileStorage
{
    private readonly string _bucketName =
        options.Value.BucketName;

    public async Task UploadAsync(
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(content);

        try
        {
            await client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = _bucketName,
                    Key = objectKey,
                    InputStream = content,
                    ContentType = contentType,
                    AutoCloseStream = false
                },
                cancellationToken);
        }
        catch (Amazon.Runtime.AmazonServiceException exception)
        {
            throw new ServiceUnavailableException(
                "File upload failed.",
                exception);
        }
    }

    public async Task<StoredFile?> DownloadAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        try
        {
            var response = await client.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = _bucketName,
                    Key = objectKey
                },
                cancellationToken);

            return new StoredFile(
                response.ResponseStream,
                response.Headers.ContentType
                    ?? "application/octet-stream",
                response.ContentLength,
                response);
        }
        catch (AmazonS3Exception exception)
            when (exception.StatusCode == HttpStatusCode.NotFound &&
                  exception.ErrorCode == "NoSuchKey")
        {
            return null;
        }
        catch (Amazon.Runtime.AmazonServiceException exception)
        {
            throw new ServiceUnavailableException(
                "File download failed.",
                exception);
        }
    }

    public async Task DeleteAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        try
        {
            await client.DeleteObjectAsync(
                new DeleteObjectRequest
                {
                    BucketName = _bucketName,
                    Key = objectKey
                },
                cancellationToken);
        }
        catch (Amazon.Runtime.AmazonServiceException exception)
        {
            throw new ServiceUnavailableException(
                "File deletion failed.",
                exception);
        }
    }

    public async Task CheckAvailabilityAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            await client.ListObjectsV2Async(
                new ListObjectsV2Request
                {
                    BucketName = _bucketName,
                    MaxKeys = 1
                },
                cancellationToken);
        }
        catch (Amazon.Runtime.AmazonServiceException exception)
        {
            throw new ServiceUnavailableException(
                "Object storage is unavailable.",
                exception);
        }
    }
}
