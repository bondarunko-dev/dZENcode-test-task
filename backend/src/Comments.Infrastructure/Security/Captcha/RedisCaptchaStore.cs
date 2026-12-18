using Comments.Application.Abstractions.Security;
using Comments.Application.Common.Exceptions;
using StackExchange.Redis;

namespace Comments.Infrastructure.Security.Captcha;

public sealed class RedisCaptchaStore(
    IConnectionMultiplexer connection) : ICaptchaStore
{
    private const string KeyPrefix = "comments:captcha:";

    public async Task SaveAsync(
        Guid id,
        string answerHash,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var database = connection.GetDatabase();

            var saved = await database.StringSetAsync(
                    GetKey(id),
                    answerHash,
                    expiry: lifetime,
                    when: When.NotExists)
                .WaitAsync(cancellationToken);

            if (!saved)
            {
                throw new ServiceUnavailableException(
                    "Unable to create CAPTCHA challenge.");
            }
        }
        catch (RedisException exception)
        {
            throw new ServiceUnavailableException(
                "CAPTCHA service is temporarily unavailable.",
                exception);
        }
    }

    public async Task<string?> ConsumeAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var database = connection.GetDatabase();

            var value = await database
                .StringGetDeleteAsync(GetKey(id))
                .WaitAsync(cancellationToken);

            return value.IsNull
                ? null
                : value.ToString();
        }
        catch (RedisException exception)
        {
            throw new ServiceUnavailableException(
                "CAPTCHA service is temporarily unavailable.",
                exception);
        }
    }

    private static RedisKey GetKey(Guid id)
    {
        return $"{KeyPrefix}{id:N}";
    }
}
