using System.Net;
using Comments.Api.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Comments.IntegrationTests.Security;

public sealed class TrustedProxyTests
{
    private static TrustedProxyResolver CreateResolver(
        string host = "127.0.0.1")
    {
        return new TrustedProxyResolver(
            Options.Create(new ReverseProxyOptions
            {
                TrustedProxyHost = host,
                DnsCacheSeconds = 10,
                DnsTimeoutMilliseconds = 2000
            }),
            TimeProvider.System,
            NullLogger<TrustedProxyResolver>.Instance);
    }

    private static DefaultHttpContext CreateContext(
        string remoteAddress,
        string forwardedAddress = "203.0.113.10",
        string forwardedProto = "https")
    {
        var context = new DefaultHttpContext();

        context.Connection.RemoteIpAddress =
            IPAddress.Parse(remoteAddress);

        context.Request.Scheme = "http";

        context.Request.Headers["X-Forwarded-For"] =
            forwardedAddress;

        context.Request.Headers["X-Forwarded-Proto"] =
            forwardedProto;

        context.Request.Headers["X-Real-IP"] =
            forwardedAddress;

        return context;
    }

    private static async Task InvokeAsync(
        HttpContext context,
        TrustedProxyResolver resolver)
    {
        var nextCalled = false;

        var middleware = new TrustedProxyMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            });

        await middleware.InvokeAsync(context, resolver);

        Assert.True(nextCalled);

        Assert.False(
            context.Request.Headers.ContainsKey(
                "X-Forwarded-For"));

        Assert.False(
            context.Request.Headers.ContainsKey(
                "X-Forwarded-Proto"));

        Assert.False(
            context.Request.Headers.ContainsKey(
                "X-Real-IP"));
    }

    [Fact]
    public async Task TrustedProxy_AcceptsForwardedAddress()
    {
        using var resolver = CreateResolver();

        var context = CreateContext("127.0.0.1");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Parse("203.0.113.10"),
            context.Connection.RemoteIpAddress);

        Assert.Equal("https", context.Request.Scheme);
    }

    [Fact]
    public async Task UntrustedProxy_CannotSpoofClientAddress()
    {
        using var resolver = CreateResolver();

        var context = CreateContext("192.0.2.20");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Parse("192.0.2.20"),
            context.Connection.RemoteIpAddress);

        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public async Task DisabledProxyConfiguration_IgnoresHeaders()
    {
        using var resolver = CreateResolver("");

        var context = CreateContext("127.0.0.1");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Loopback,
            context.Connection.RemoteIpAddress);

        Assert.Equal("http", context.Request.Scheme);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("")]
    [InlineData("203.0.113.10, 203.0.113.11")]
    [InlineData("999.999.999.999")]
    public async Task InvalidForwardedAddress_IsRejected(
        string forwardedAddress)
    {
        using var resolver = CreateResolver();

        var context = CreateContext(
            "127.0.0.1",
            forwardedAddress);

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Loopback,
            context.Connection.RemoteIpAddress);

        Assert.Equal("http", context.Request.Scheme);
    }

    [Theory]
    [InlineData("ftp")]
    [InlineData("javascript")]
    [InlineData("https,http")]
    [InlineData("")]
    public async Task InvalidForwardedProtocol_IsRejected(
        string protocol)
    {
        using var resolver = CreateResolver();

        var context = CreateContext(
            "127.0.0.1",
            forwardedProto: protocol);

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Loopback,
            context.Connection.RemoteIpAddress);

        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public async Task MultipleForwardedAddresses_AreRejected()
    {
        using var resolver = CreateResolver();

        var context = CreateContext("127.0.0.1");

        context.Request.Headers["X-Forwarded-For"] =
            new Microsoft.Extensions.Primitives.StringValues(
                new[] { "203.0.113.10", "203.0.113.11" });

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Loopback,
            context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task MissingForwardedProtocol_IsRejected()
    {
        using var resolver = CreateResolver();

        var context = CreateContext("127.0.0.1");

        context.Request.Headers.Remove(
            "X-Forwarded-Proto");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Loopback,
            context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task MappedIpv6ProxyAddress_IsNormalized()
    {
        using var resolver = CreateResolver();

        var context = CreateContext("::ffff:127.0.0.1");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Parse("203.0.113.10"),
            context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task MappedIpv6ClientAddress_IsNormalized()
    {
        using var resolver = CreateResolver();

        var context = CreateContext(
            "127.0.0.1",
            "::ffff:203.0.113.10");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Parse("203.0.113.10"),
            context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task MissingRemoteAddress_IsNotTrusted()
    {
        using var resolver = CreateResolver();

        var context = CreateContext("127.0.0.1");

        context.Connection.RemoteIpAddress = null;

        await InvokeAsync(context, resolver);

        Assert.Null(
            context.Connection.RemoteIpAddress);

        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public async Task NativeIpv6ClientAddress_IsAccepted()
    {
        using var resolver = CreateResolver();

        var context = CreateContext(
            "127.0.0.1",
            "2001:db8::10");

        await InvokeAsync(context, resolver);

        Assert.Equal(
            IPAddress.Parse("2001:db8::10"),
            context.Connection.RemoteIpAddress);
    }
}
