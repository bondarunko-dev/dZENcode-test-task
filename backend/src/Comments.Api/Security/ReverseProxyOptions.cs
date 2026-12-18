namespace Comments.Api.Security;

public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    public string TrustedProxyHost { get; init; } = string.Empty;

    public int DnsCacheSeconds { get; init; } = 10;

    public int DnsTimeoutMilliseconds { get; init; } = 2000;
}
