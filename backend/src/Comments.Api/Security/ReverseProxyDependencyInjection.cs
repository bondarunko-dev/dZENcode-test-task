namespace Comments.Api.Security;

public static class ReverseProxyDependencyInjection
{
    public static IServiceCollection AddReverseProxyConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<ReverseProxyOptions>()
            .Bind(configuration.GetSection(
                ReverseProxyOptions.SectionName))
            .Validate(
                options =>
                    options.DnsCacheSeconds > 0 &&
                    options.DnsTimeoutMilliseconds > 0,
                "Reverse proxy configuration is invalid.")
            .ValidateOnStart();

        services.AddSingleton<TrustedProxyResolver>();

        return services;
    }
}
