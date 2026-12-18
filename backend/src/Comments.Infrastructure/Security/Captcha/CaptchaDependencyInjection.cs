using Comments.Application.Abstractions.Security;
using Comments.Application.Security.Captcha;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.Infrastructure.Security.Captcha;

public static class CaptchaDependencyInjection
{
    public static IServiceCollection AddCaptchaInfrastructure(
        this IServiceCollection services)
    {
        services.AddSingleton<ICaptchaStore, RedisCaptchaStore>();

        services.AddSingleton<
            ICaptchaImageGenerator,
            CaptchaImageGenerator>();

        services.AddSingleton<ICaptchaService, CaptchaService>();

        return services;
    }
}
