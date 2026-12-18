using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Comments.Application.Abstractions.Security;
using Comments.Application.Security.Captcha;

namespace Comments.UnitTests.Application.Security;

public sealed class CaptchaServiceTests
{
    private readonly FakeCaptchaStore _store = new();
    private readonly FakeImageGenerator _imageGenerator = new();

    private CaptchaService CreateService()
    {
        return new CaptchaService(_store, _imageGenerator);
    }

    [Fact]
    public async Task GenerateAsync_ReturnsValidChallenge()
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        Assert.NotEqual(Guid.Empty, challenge.Id);
        Assert.Equal(300, challenge.ExpiresInSeconds);

        Assert.Equal(
            FakeImageGenerator.ImageBytes,
            Convert.FromBase64String(challenge.ImageBase64));

        Assert.NotNull(_imageGenerator.LastCode);

        Assert.Matches(
            "^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{6}$",
            _imageGenerator.LastCode);
    }

    [Fact]
    public async Task GenerateAsync_StoresHashInsteadOfPlainText()
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        var code = Assert.IsType<string>(
            _imageGenerator.LastCode);

        var expectedHash = Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(code)));

        Assert.True(
            _store.Values.TryGetValue(
                challenge.Id,
                out var storedHash));

        Assert.Equal(expectedHash, storedHash);
        Assert.NotEqual(code, storedHash);

        Assert.Equal(
            TimeSpan.FromSeconds(300),
            _store.LastLifetime);
    }

    [Fact]
    public async Task GenerateAsync_ReturnsDifferentIdentifiers()
    {
        var service = CreateService();

        var first = await service.GenerateAsync();
        var second = await service.GenerateAsync();

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task VerifyAsync_AcceptsCorrectAnswer()
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        var result = await service.VerifyAsync(
            challenge.Id,
            _imageGenerator.LastCode);

        Assert.True(result);
    }

    [Fact]
    public async Task VerifyAsync_NormalizesCaseAndWhitespace()
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        var code = Assert.IsType<string>(
            _imageGenerator.LastCode);

        var answer = $"  {code.ToLowerInvariant()}  ";

        Assert.True(
            await service.VerifyAsync(
                challenge.Id,
                answer));
    }

    [Fact]
    public async Task VerifyAsync_RejectsRepeatedAnswer()
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        var answer = _imageGenerator.LastCode;

        Assert.True(
            await service.VerifyAsync(
                challenge.Id,
                answer));

        Assert.False(
            await service.VerifyAsync(
                challenge.Id,
                answer));
    }

    [Fact]
    public async Task VerifyAsync_WrongAnswerConsumesChallenge()
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        var correctAnswer = Assert.IsType<string>(
            _imageGenerator.LastCode);

        var wrongAnswer = correctAnswer == "AAAAAA"
            ? "BBBBBB"
            : "AAAAAA";

        Assert.False(
            await service.VerifyAsync(
                challenge.Id,
                wrongAnswer));

        Assert.False(
            await service.VerifyAsync(
                challenge.Id,
                correctAnswer));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABC")]
    [InlineData("ABCDEFG")]
    [InlineData("000000")]
    [InlineData("111111")]
    [InlineData("OOOOOO")]
    [InlineData("IIIIII")]
    [InlineData("ABC!23")]
    [InlineData("ABC 23")]
    public async Task VerifyAsync_RejectsInvalidAnswer(
        string? answer)
    {
        var service = CreateService();

        var challenge = await service.GenerateAsync();

        Assert.False(
            await service.VerifyAsync(
                challenge.Id,
                answer));

        Assert.False(
            _store.Values.ContainsKey(challenge.Id));
    }

    [Fact]
    public async Task VerifyAsync_RejectsUnknownIdentifier()
    {
        var service = CreateService();

        Assert.False(
            await service.VerifyAsync(
                Guid.NewGuid(),
                "ABC234"));
    }

    [Fact]
    public async Task VerifyAsync_RejectsEmptyIdentifier()
    {
        var service = CreateService();

        Assert.False(
            await service.VerifyAsync(
                Guid.Empty,
                "ABC234"));

        Assert.Equal(0, _store.ConsumeCalls);
    }

    [Fact]
    public async Task GenerateAsync_ObservesCancellation()
    {
        var service = CreateService();

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.GenerateAsync(cancellation.Token));

        Assert.Empty(_store.Values);
    }

    private sealed class FakeCaptchaStore : ICaptchaStore
    {
        public ConcurrentDictionary<Guid, string> Values { get; }
            = new();

        public TimeSpan LastLifetime { get; private set; }

        public int ConsumeCalls { get; private set; }

        public Task SaveAsync(
            Guid id,
            string answerHash,
            TimeSpan lifetime,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Values[id] = answerHash;
            LastLifetime = lifetime;

            return Task.CompletedTask;
        }

        public Task<string?> ConsumeAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ConsumeCalls++;

            Values.TryRemove(id, out var value);

            return Task.FromResult(value);
        }
    }

    private sealed class FakeImageGenerator
        : ICaptchaImageGenerator
    {
        public static readonly byte[] ImageBytes =
            [1, 2, 3, 4];

        public string? LastCode { get; private set; }

        public byte[] Generate(string code)
        {
            LastCode = code;

            return ImageBytes;
        }
    }
}
