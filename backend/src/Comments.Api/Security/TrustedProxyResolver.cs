using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace Comments.Api.Security;

public sealed class TrustedProxyResolver(
    IOptions<ReverseProxyOptions> options,
    TimeProvider timeProvider,
    ILogger<TrustedProxyResolver> logger)
    : IDisposable
{
    private readonly ReverseProxyOptions _options = options.Value;

    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private sealed record DnsSnapshot(
        IPAddress[] Addresses,
        DateTimeOffset ExpiresAt);

    private DnsSnapshot _snapshot = new(
        [],
        DateTimeOffset.MinValue);

    public async Task<bool> IsTrustedAsync(
        IPAddress? address,
        CancellationToken cancellationToken)
    {
        if (address is null ||
            string.IsNullOrWhiteSpace(_options.TrustedProxyHost))
        {
            return false;
        }

        var normalizedAddress = Normalize(address);

        var snapshot = Volatile.Read(ref _snapshot);

        if (snapshot.ExpiresAt <= timeProvider.GetUtcNow())
        {
            await RefreshAsync(cancellationToken);

            snapshot = Volatile.Read(ref _snapshot);
        }

        return snapshot.Addresses.Contains(normalizedAddress);
    }

    private async Task RefreshAsync(
        CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken);

        try
        {
            var snapshot = Volatile.Read(ref _snapshot);

            if (snapshot.ExpiresAt > timeProvider.GetUtcNow())
            {
                return;
            }

            IPAddress[] addresses;

            var cacheSeconds = _options.DnsCacheSeconds;

            using var timeout =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeout.CancelAfter(
                _options.DnsTimeoutMilliseconds);

            try
            {
                addresses = await Dns.GetHostAddressesAsync(
                    _options.TrustedProxyHost,
                    timeout.Token);

                addresses = addresses
                    .Select(Normalize)
                    .Distinct()
                    .ToArray();
            }
            catch (SocketException exception)
            {
                logger.LogWarning(
                    exception,
                    "Trusted proxy DNS resolution failed for {Host}.",
                    _options.TrustedProxyHost);

                addresses = [];
                cacheSeconds = 2;
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    "Trusted proxy DNS resolution timed out for {Host}.",
                    _options.TrustedProxyHost);

                addresses = [];
                cacheSeconds = 2;
            }

            Volatile.Write(
                ref _snapshot,
                new DnsSnapshot(
                    addresses,
                    timeProvider.GetUtcNow().AddSeconds(cacheSeconds)));
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static IPAddress Normalize(IPAddress address)
    {
        return address.IsIPv4MappedToIPv6
            ? address.MapToIPv4()
            : address;
    }

    public void Dispose()
    {
        _refreshLock.Dispose();
    }
}
