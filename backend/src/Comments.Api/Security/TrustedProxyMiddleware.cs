using System.Net;

namespace Comments.Api.Security;

public sealed class TrustedProxyMiddleware(
    RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        TrustedProxyResolver resolver)
    {
        var forwardedFor =
            context.Request.Headers["X-Forwarded-For"];

        var forwardedProto =
            context.Request.Headers["X-Forwarded-Proto"];

        if (forwardedFor.Count == 1 &&
            forwardedProto.Count == 1 &&
            IPAddress.TryParse(
                forwardedFor[0],
                out var clientAddress) &&
            forwardedProto[0] is "http" or "https" &&
            await resolver.IsTrustedAsync(
                context.Connection.RemoteIpAddress,
                context.RequestAborted))
        {
            context.Connection.RemoteIpAddress =
                clientAddress.IsIPv4MappedToIPv6
                    ? clientAddress.MapToIPv4()
                    : clientAddress;

            context.Request.Scheme = forwardedProto[0]!;
        }

        context.Request.Headers.Remove("X-Forwarded-For");
        context.Request.Headers.Remove("X-Forwarded-Proto");
        context.Request.Headers.Remove("X-Real-IP");

        await next(context);
    }
}
