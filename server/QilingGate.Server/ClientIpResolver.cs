using System.Net;
using Microsoft.AspNetCore.Http;

namespace QilingGate.Server;

/// <summary>
/// Resolves the real client IP for rate limiting when QilingGate runs behind a reverse proxy
/// (Nginx, Caddy, Traefik, Cloudflare Tunnel, ...).
///
/// Forwarding headers are honored ONLY when the direct peer is a configured trusted proxy;
/// otherwise any client could spoof <c>X-Forwarded-For</c> to dodge per-IP limits.
/// With no trusted proxies configured (the default) the socket peer address is used.
/// </summary>
public sealed class ClientIpResolver
{
    private readonly IReadOnlyList<IPNetwork> _trusted;
    private readonly string? _clientIpHeader;

    public ClientIpResolver(IReadOnlyList<IPNetwork> trustedNetworks, string? clientIpHeader = null)
    {
        _trusted = trustedNetworks;
        _clientIpHeader = string.IsNullOrWhiteSpace(clientIpHeader) ? null : clientIpHeader.Trim();
    }

    public bool HasTrustedProxies => _trusted.Count > 0;

    /// <summary>
    /// Parses a comma-separated list of IPs, CIDRs and keywords:
    /// <c>loopback</c> (127.0.0.0/8, ::1) and <c>private</c> (RFC 1918, IPv6 ULA, plus loopback; typical Docker networks).
    /// </summary>
    public static IReadOnlyList<IPNetwork> ParseTrustedProxies(string? spec)
    {
        var list = new List<IPNetwork>();
        if (string.IsNullOrWhiteSpace(spec)) return list;

        foreach (var raw in spec.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "loopback":
                    list.Add(IPNetwork.Parse("127.0.0.0/8"));
                    list.Add(IPNetwork.Parse("::1/128"));
                    continue;
                case "private":
                    list.Add(IPNetwork.Parse("127.0.0.0/8"));
                    list.Add(IPNetwork.Parse("::1/128"));
                    list.Add(IPNetwork.Parse("10.0.0.0/8"));
                    list.Add(IPNetwork.Parse("172.16.0.0/12"));
                    list.Add(IPNetwork.Parse("192.168.0.0/16"));
                    list.Add(IPNetwork.Parse("fc00::/7"));
                    continue;
            }

            if (raw.Contains('/'))
            {
                if (!IPNetwork.TryParse(raw, out var net))
                    throw new FormatException($"LINGKEY_TRUSTED_PROXIES: invalid CIDR '{raw}'.");
                list.Add(net);
            }
            else
            {
                if (!IPAddress.TryParse(raw, out var ip))
                    throw new FormatException($"LINGKEY_TRUSTED_PROXIES: invalid IP address '{raw}'.");
                ip = Normalize(ip);
                list.Add(new IPNetwork(ip, ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128));
            }
        }
        return list;
    }

    public string Resolve(HttpContext ctx) =>
        Resolve(ctx.Connection.RemoteIpAddress, ctx.Request.Headers["X-Forwarded-For"].ToString(),
            _clientIpHeader is null ? null : ctx.Request.Headers[_clientIpHeader].ToString());

    public string Resolve(IPAddress? remote, string? xForwardedFor, string? clientIpHeaderValue = null)
    {
        if (remote is null) return "unknown";
        remote = Normalize(remote);
        if (!IsTrusted(remote)) return remote.ToString();

        // Dedicated single-value header set by a trusted edge (e.g. CF-Connecting-IP, X-Real-IP).
        if (_clientIpHeader is not null && IPAddress.TryParse(clientIpHeaderValue?.Trim(), out var headerIp))
            return Normalize(headerIp).ToString();

        if (string.IsNullOrWhiteSpace(xForwardedFor)) return remote.ToString();

        // Walk right-to-left: the right-most entry was appended by the closest proxy.
        // The first address that is not a trusted proxy is the real client.
        var hops = xForwardedFor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var candidate = remote;
        for (var i = hops.Length - 1; i >= 0; i--)
        {
            if (!TryParseHop(hops[i], out var hop)) break; // garbage => stop at last known-good hop
            candidate = hop;
            if (!IsTrusted(hop)) break;
        }
        return candidate.ToString();
    }

    private bool IsTrusted(IPAddress ip)
    {
        foreach (var net in _trusted)
            if (net.Contains(ip)) return true;
        return false;
    }

    private static bool TryParseHop(string value, out IPAddress ip)
    {
        var v = value.Trim().Trim('"');
        // Strip optional port: "1.2.3.4:5678" or "[2001:db8::1]:443"
        if (v.StartsWith('[') && v.Contains(']')) v = v[1..v.IndexOf(']')];
        else if (v.Count(c => c == ':') == 1) v = v[..v.IndexOf(':')];
        if (IPAddress.TryParse(v, out var parsed))
        {
            ip = Normalize(parsed);
            return true;
        }
        ip = IPAddress.None;
        return false;
    }

    private static IPAddress Normalize(IPAddress ip) => ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
}
