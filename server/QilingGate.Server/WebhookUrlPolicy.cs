using System.Net;
using System.Net.Sockets;

namespace QilingGate.Server;

/// <summary>
/// SSRF guard for outbound webhook deliveries.
///
/// Admins configure webhook URLs, so a compromised or careless admin account must not be able to
/// make the server call internal services (127.0.0.1, Docker/K8s networks, cloud metadata at
/// 169.254.169.254, ...). Unless private targets are explicitly allowed:
///   * only https:// URLs are accepted;
///   * literal IP hosts and "localhost" must be public;
///   * every outbound connection re-checks the DNS-resolved address at connect time,
///     which also defeats DNS rebinding and redirects to internal hosts.
/// </summary>
public sealed class WebhookUrlPolicy
{
    public bool AllowPrivateNetworks { get; }

    public WebhookUrlPolicy(bool allowPrivateNetworks) => AllowPrivateNetworks = allowPrivateNetworks;

    /// <summary>Returns null when the URL is acceptable, otherwise a machine-readable error code.</summary>
    public string? Validate(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return "invalid_webhook_url_scheme";
        if (!string.IsNullOrEmpty(uri.UserInfo))
            return "webhook_url_userinfo_not_allowed";
        if (AllowPrivateNetworks)
            return null;

        if (uri.Scheme != Uri.UriSchemeHttps)
            return "webhook_url_must_use_https";
        if (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
            return "webhook_url_private_address";
        if (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var literal) && !IsPublicAddress(literal))
            return "webhook_url_private_address";
        return null;
    }

    /// <summary>HttpClient for webhook delivery: short timeout, no redirects, connect-time address check.</summary>
    public HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            UseProxy = false,
            ConnectCallback = ConnectAsync,
        };
        return new HttpClient(handler);
    }

    private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext ctx, CancellationToken ct)
    {
        var host = ctx.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal)
            ? new[] { literal }
            : await Dns.GetHostAddressesAsync(host, ct);

        if (!AllowPrivateNetworks)
            addresses = addresses.Where(IsPublicAddress).ToArray();
        if (addresses.Length == 0)
            throw new HttpRequestException($"webhook_url_private_address: '{host}' does not resolve to a public address");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // Connect only to the vetted addresses, never re-resolving the host name.
            await socket.ConnectAsync(addresses, ctx.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static readonly (IPAddress Net, int Prefix)[] BlockedV4 =
    {
        (IPAddress.Parse("0.0.0.0"), 8),        // "this" network
        (IPAddress.Parse("10.0.0.0"), 8),       // RFC1918
        (IPAddress.Parse("100.64.0.0"), 10),    // CGNAT
        (IPAddress.Parse("127.0.0.0"), 8),      // loopback
        (IPAddress.Parse("169.254.0.0"), 16),   // link-local / cloud metadata
        (IPAddress.Parse("172.16.0.0"), 12),    // RFC1918
        (IPAddress.Parse("192.0.0.0"), 24),     // IETF protocol assignments
        (IPAddress.Parse("192.0.2.0"), 24),     // TEST-NET-1
        (IPAddress.Parse("192.168.0.0"), 16),   // RFC1918
        (IPAddress.Parse("198.18.0.0"), 15),    // benchmarking
        (IPAddress.Parse("198.51.100.0"), 24),  // TEST-NET-2
        (IPAddress.Parse("203.0.113.0"), 24),   // TEST-NET-3
        (IPAddress.Parse("224.0.0.0"), 4),      // multicast
        (IPAddress.Parse("240.0.0.0"), 4),      // reserved + broadcast
    };

    private static readonly (IPAddress Net, int Prefix)[] BlockedV6 =
    {
        (IPAddress.Parse("::"), 128),           // unspecified
        (IPAddress.Parse("::1"), 128),          // loopback
        (IPAddress.Parse("fc00::"), 7),         // unique local
        (IPAddress.Parse("fe80::"), 10),        // link-local
        (IPAddress.Parse("ff00::"), 8),         // multicast
        (IPAddress.Parse("2001:db8::"), 32),    // documentation
        (IPAddress.Parse("100::"), 64),         // discard-only
    };

    public static bool IsPublicAddress(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = ip.GetAddressBytes();
            // NAT64 (64:ff9b::/96) and IPv4-compatible (::a.b.c.d) embed an IPv4 address: judge that address.
            var isNat64 = b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && b.Skip(4).Take(8).All(x => x == 0);
            var isV4Compat = b.Take(12).All(x => x == 0) && !(b[12] == 0 && b[13] == 0 && b[14] == 0 && b[15] <= 1);
            if (isNat64 || isV4Compat)
                return IsPublicAddress(new IPAddress(b[12..16]));
            return !BlockedV6.Any(n => InPrefix(ip, n.Net, n.Prefix));
        }

        return !BlockedV4.Any(n => InPrefix(ip, n.Net, n.Prefix));
    }

    private static bool InPrefix(IPAddress ip, IPAddress net, int prefix)
    {
        if (ip.AddressFamily != net.AddressFamily) return false;
        var a = ip.GetAddressBytes();
        var b = net.GetAddressBytes();
        var full = prefix / 8;
        for (var i = 0; i < full; i++)
            if (a[i] != b[i]) return false;
        var rem = prefix % 8;
        if (rem == 0) return true;
        var mask = (byte)(0xFF << (8 - rem));
        return (a[full] & mask) == (b[full] & mask);
    }
}
