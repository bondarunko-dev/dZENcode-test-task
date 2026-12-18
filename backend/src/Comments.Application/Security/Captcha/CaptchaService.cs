using System.Security.Cryptography;
using System.Text;
using Comments.Application.Abstractions.Security;

namespace Comments.Application.Security.Captcha;

public sealed class CaptchaService(
    ICaptchaStore store,
    ICaptchaImageGenerator imageGenerator) : ICaptchaService
{
    public const int CodeLength = 6;
    public const int LifetimeSeconds = 300;

    private const string Alphabet =
        "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public async Task<CaptchaChallenge> GenerateAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var id = Guid.NewGuid();
        var code = GenerateCode();
        var image = imageGenerator.Generate(code);

        await store.SaveAsync(
            id,
            ComputeHash(code),
            TimeSpan.FromSeconds(LifetimeSeconds),
            cancellationToken);

        return new CaptchaChallenge(
            id,
            Convert.ToBase64String(image),
            LifetimeSeconds);
    }

    public async Task<bool> VerifyAsync(
        Guid id,
        string? answer,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return false;
        }

        var storedHash = await store.ConsumeAsync(
            id,
            cancellationToken);

        if (storedHash is null ||
            string.IsNullOrWhiteSpace(answer))
        {
            return false;
        }

        var normalized = answer.Trim().ToUpperInvariant();

        if (normalized.Length != CodeLength ||
            normalized.Any(character =>
                !Alphabet.Contains(character)))
        {
            return false;
        }

        var submittedHash = ComputeHash(normalized);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(storedHash),
            Encoding.ASCII.GetBytes(submittedHash));
    }

    private static string GenerateCode()
    {
        var characters = new char[CodeLength];

        for (var index = 0; index < characters.Length; index++)
        {
            characters[index] = Alphabet[
                RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(characters);
    }

    private static string ComputeHash(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);

        return Convert.ToHexString(
            SHA256.HashData(bytes));
    }
}
