namespace Comments.Application.Abstractions.Security;

public interface ICaptchaStore
{
    Task SaveAsync(
        Guid id,
        string answerHash,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default);

    Task<string?> ConsumeAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
