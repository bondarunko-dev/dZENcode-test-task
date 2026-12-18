using Comments.Application.Abstractions.Security;
using Comments.Application.Security.Captcha;
using Comments.Infrastructure.Security.Captcha;
using Comments.IntegrationTests.Collections;
using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests.Security;

[Collection(RedisCollection.Name)]
public sealed class CaptchaConcurrencyTests(
    RedisFixture fixture)
{
    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(50)]
    [InlineData(100)]
    public async Task VerifyAsync_OnlyOneConcurrentRequestSucceeds(
        int concurrentRequests)
    {
        var store = new RedisCaptchaStore(
            fixture.Connection);

        var generator = new CapturingImageGenerator();

        var service = new CaptchaService(
            store,
            generator);

        var challenge = await service.GenerateAsync();

        var answer = Assert.IsType<string>(
            generator.LastCode);

        var tasks = Enumerable.Range(0, concurrentRequests)
            .Select(_ =>
                service.VerifyAsync(
                    challenge.Id,
                    answer))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results, result => result);

        Assert.Equal(
            concurrentRequests - 1,
            results.Count(result => !result));

        Assert.False(
            await service.VerifyAsync(
                challenge.Id,
                answer));
    }

    [Fact]
    public async Task VerifyAsync_WrongAnswerPreventsFurtherUse()
    {
        var store = new RedisCaptchaStore(
            fixture.Connection);

        var generator = new CapturingImageGenerator();

        var service = new CaptchaService(
            store,
            generator);

        var challenge = await service.GenerateAsync();

        var correctAnswer = Assert.IsType<string>(
            generator.LastCode);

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

    private sealed class CapturingImageGenerator
        : ICaptchaImageGenerator
    {
        public string? LastCode { get; private set; }

        public byte[] Generate(string code)
        {
            LastCode = code;

            return [1, 2, 3, 4];
        }
    }
}
