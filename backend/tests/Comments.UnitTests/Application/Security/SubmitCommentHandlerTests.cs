using Comments.Application.Abstractions.Security;
using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.Comments.Commands.SubmitComment;
using Comments.Application.Common.Exceptions;
using Comments.Application.Security.Captcha;

namespace Comments.UnitTests.Application.Security;

public sealed class SubmitCommentHandlerTests
{
    private static CreateCommentCommand CreateValidComment()
    {
        return new CreateCommentCommand(
            "TestUser",
            "test@example.com",
            null,
            "Valid comment",
            null);
    }

    private static SubmitCommentHandler CreateHandler(
        FakeCaptchaService captcha)
    {
        return new SubmitCommentHandler(
            null!,
            new CreateCommentValidator(),
            captcha,
            null!,
            null!,
            null!);
    }

    [Fact]
    public async Task HandleAsync_InvalidComment_DoesNotConsumeCaptcha()
    {
        var captcha = new FakeCaptchaService();

        var handler = CreateHandler(captcha);

        var comment = CreateValidComment() with
        {
            Email = "invalid-email"
        };

        var command = new SubmitCommentCommand(
            comment,
            Guid.NewGuid(),
            "ABC234");

        await Assert.ThrowsAsync<ValidationException>(
            () => handler.HandleAsync(command));

        Assert.Equal(0, captcha.VerifyCalls);
    }

    [Fact]
    public async Task HandleAsync_InvalidXhtml_DoesNotConsumeCaptcha()
    {
        var captcha = new FakeCaptchaService();

        var handler = CreateHandler(captcha);

        var comment = CreateValidComment() with
        {
            Text = "<script>alert(1)</script>"
        };

        var command = new SubmitCommentCommand(
            comment,
            Guid.NewGuid(),
            "ABC234");

        await Assert.ThrowsAsync<ValidationException>(
            () => handler.HandleAsync(command));

        Assert.Equal(0, captcha.VerifyCalls);
    }

    [Fact]
    public async Task HandleAsync_MissingCaptchaId_DoesNotVerify()
    {
        var captcha = new FakeCaptchaService();

        var handler = CreateHandler(captcha);

        var command = new SubmitCommentCommand(
            CreateValidComment(),
            Guid.Empty,
            "ABC234");

        await Assert.ThrowsAsync<ValidationException>(
            () => handler.HandleAsync(command));

        Assert.Equal(0, captcha.VerifyCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC234")]
    public async Task HandleAsync_RejectedCaptcha_PreventsCreation(
        string? answer)
    {
        var captcha = new FakeCaptchaService();

        var handler = CreateHandler(captcha);

        var id = Guid.NewGuid();

        var command = new SubmitCommentCommand(
            CreateValidComment(),
            id,
            answer);

        await Assert.ThrowsAsync<ValidationException>(
            () => handler.HandleAsync(command));

        Assert.Equal(1, captcha.VerifyCalls);
        Assert.Equal(id, captcha.LastId);
        Assert.Equal(answer, captcha.LastAnswer);
    }

    [Fact]
    public async Task HandleAsync_CaptchaUnavailable_PreventsCreation()
    {
        var captcha = new FakeCaptchaService
        {
            Failure = new ServiceUnavailableException(
                "CAPTCHA unavailable.")
        };

        var handler = CreateHandler(captcha);

        var command = new SubmitCommentCommand(
            CreateValidComment(),
            Guid.NewGuid(),
            "ABC234");

        await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => handler.HandleAsync(command));

        Assert.Equal(1, captcha.VerifyCalls);
    }

    private sealed class FakeCaptchaService : ICaptchaService
    {
        public int VerifyCalls { get; private set; }

        public Guid LastId { get; private set; }

        public string? LastAnswer { get; private set; }

        public Exception? Failure { get; init; }

        public Task<CaptchaChallenge> GenerateAsync(
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<bool> VerifyAsync(
            Guid id,
            string? answer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            VerifyCalls++;
            LastId = id;
            LastAnswer = answer;

            if (Failure is not null)
            {
                return Task.FromException<bool>(Failure);
            }

            return Task.FromResult(false);
        }
    }
}
