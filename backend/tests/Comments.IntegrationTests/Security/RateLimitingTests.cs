using System.Net;
using System.Net.Http.Json;
using Comments.Api.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.IntegrationTests.Security;

public sealed class RateLimitingTests
{
    private static async Task<WebApplication> CreateApplicationAsync()
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:CaptchaPermitLimit"] = "3",
                ["RateLimiting:CommentWritePermitLimit"] = "2",
                ["RateLimiting:CommentReadPermitLimit"] = "5",
                ["RateLimiting:WindowSeconds"] = "4",
                ["RateLimiting:SegmentsPerWindow"] = "2",
                ["ReverseProxy:TrustedProxyHost"] = "127.0.0.1"
            });

        builder.Services.AddSingleton<TimeProvider>(
            TimeProvider.System);

        builder.Services.AddReverseProxyConfiguration(
            builder.Configuration);

        builder.Services.AddApplicationRateLimiting(
            builder.Configuration);

        var app = builder.Build();

        // Test-only middleware for simulating transport-level IPs.
        app.Use(async (context, next) =>
        {
            var address =
                context.Request.Headers["X-Test-Remote-IP"]
                    .ToString();

            context.Connection.RemoteIpAddress =
                IPAddress.TryParse(address, out var parsed)
                    ? parsed
                    : IPAddress.Parse("192.0.2.10");

            context.Request.Headers.Remove(
                "X-Test-Remote-IP");

            await next(context);
        });

        app.UseMiddleware<TrustedProxyMiddleware>();

        app.UseRouting();
        app.UseRateLimiter();

        app.MapGet(
                "/api/captcha",
                () => Results.Ok())
            .RequireRateLimiting(
                RateLimitingPolicies.Captcha);

        app.MapPost(
                "/api/comments",
                () => Results.Ok())
            .RequireRateLimiting(
                RateLimitingPolicies.CommentWrite);

        app.MapGet(
                "/api/comments",
                () => Results.Ok())
            .RequireRateLimiting(
                RateLimitingPolicies.CommentRead);

        app.MapGet(
                "/api/comments/{id:long}/replies",
                () => Results.Ok())
            .RequireRateLimiting(
                RateLimitingPolicies.CommentRead);

        app.MapGet(
            "/health/live",
            () => Results.Ok());

        await app.StartAsync();

        return app;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string remoteAddress = "192.0.2.10",
        string? forwardedAddress = null)
    {
        using var request =
            new HttpRequestMessage(method, path);

        request.Headers.Add(
            "X-Test-Remote-IP",
            remoteAddress);

        if (forwardedAddress is not null)
        {
            request.Headers.Add(
                "X-Forwarded-For",
                forwardedAddress);

            request.Headers.Add(
                "X-Forwarded-Proto",
                "https");
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpStatusCode> GetStatusAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string remoteAddress = "192.0.2.10",
        string? forwardedAddress = null)
    {
        using var response = await SendAsync(
            client,
            method,
            path,
            remoteAddress,
            forwardedAddress);

        return response.StatusCode;
    }

    [Theory]
    [InlineData("GET", "/api/captcha", 3)]
    [InlineData("POST", "/api/comments", 2)]
    [InlineData("GET", "/api/comments", 5)]
    public async Task Endpoint_RejectsRequestsAboveLimit(
        string method,
        string path,
        int limit)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        var httpMethod = new HttpMethod(method);

        for (var index = 0; index < limit; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    httpMethod,
                    path));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                httpMethod,
                path));
    }

    [Fact]
    public async Task RejectedRequest_ReturnsProblemDetails()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha"));
        }

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/captcha");

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        Assert.NotNull(response.Headers.RetryAfter);

        Assert.True(
            response.Headers.RetryAfter.Delta >
            TimeSpan.Zero);

        var problem = await response.Content
            .ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.Equal(429, problem.Status);
        Assert.Equal("Too many requests.", problem.Title);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }

    [Fact]
    public async Task DifferentClientAddresses_HaveSeparateLimits()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha",
                    "192.0.2.10"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha",
                "192.0.2.10"));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha",
                "192.0.2.11"));
    }

    [Fact]
    public async Task DifferentPolicies_HaveSeparateLimits()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha"));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/comments"));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                client,
                HttpMethod.Post,
                "/api/comments"));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/health/live"));
    }

    [Fact]
    public async Task ReadEndpoints_ShareSamePolicyLimit()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 5; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/comments"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/comments/1/replies"));
    }

    [Fact]
    public async Task UntrustedForwardedHeaders_CannotBypassLimit()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 1; index <= 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha",
                    "192.0.2.10",
                    $"203.0.113.{index}"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha",
                "192.0.2.10",
                "203.0.113.100"));
    }

    [Fact]
    public async Task TrustedProxy_PartitionsByForwardedClient()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha",
                    "127.0.0.1",
                    "203.0.113.10"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha",
                "127.0.0.1",
                "203.0.113.10"));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha",
                "127.0.0.1",
                "203.0.113.11"));
    }

    [Fact]
    public async Task MappedIpv6Address_SharesIpv4Limit()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha",
                    "192.0.2.10"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha",
                "::ffff:192.0.2.10"));
    }

    [Fact]
    public async Task ConcurrentRequests_RespectPermitLimit()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => GetStatusAsync(
                client,
                HttpMethod.Post,
                "/api/comments"))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Equal(
            2,
            results.Count(
                status => status == HttpStatusCode.OK));

        Assert.Equal(
            18,
            results.Count(
                status =>
                    status == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task RateLimit_RecoversAfterWindowExpires()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(
                    client,
                    HttpMethod.Get,
                    "/api/captcha"));
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha"));

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(12));

        while (true)
        {
            await Task.Delay(250, timeout.Token);

            var status = await GetStatusAsync(
                client,
                HttpMethod.Get,
                "/api/captcha");

            if (status == HttpStatusCode.OK)
            {
                break;
            }

            Assert.Equal(
                HttpStatusCode.TooManyRequests,
                status);
        }
    }
}
