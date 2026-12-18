using System.Net;
using QilingGate.Server;
using Xunit;

namespace QilingGate.Tests;

public sealed class ClientIpResolverTests
{
    private static ClientIpResolver Make(string? trusted, string? header = null) =>
        new(ClientIpResolver.ParseTrustedProxies(trusted), header);

    [Fact]
    public void NoTrustedProxies_IgnoresForwardedHeaders()
    {
        var r = Make(null);
        Assert.Equal("172.18.0.5", r.Resolve(IPAddress.Parse("172.18.0.5"), "203.0.113.7"));
    }

    [Fact]
    public void TrustedProxy_UsesForwardedClient()
    {
        var r = Make("private");
        Assert.Equal("203.0.113.7", r.Resolve(IPAddress.Parse("172.18.0.5"), "203.0.113.7"));
    }

    [Fact]
    public void UntrustedPeer_CannotSpoofForwardedFor()
    {
        var r = Make("private");
        Assert.Equal("198.51.100.9", r.Resolve(IPAddress.Parse("198.51.100.9"), "1.1.1.1"));
    }

    [Fact]
    public void SpoofedLeftmostEntry_IsIgnored_RightmostUntrustedWins()
    {
        // Client sent "X-Forwarded-For: 6.6.6.6"; proxy appended the real address.
        var r = Make("private");
        Assert.Equal("203.0.113.7", r.Resolve(IPAddress.Parse("10.0.0.2"), "6.6.6.6, 203.0.113.7, 10.0.0.3"));
    }

    [Fact]
    public void ClientIpHeader_PreferredOnlyFromTrustedPeer()
    {
        var r = Make("127.0.0.1", "CF-Connecting-IP");
        Assert.Equal("203.0.113.8", r.Resolve(IPAddress.Parse("127.0.0.1"), null, "203.0.113.8"));
        Assert.Equal("198.51.100.1", r.Resolve(IPAddress.Parse("198.51.100.1"), null, "203.0.113.8"));
    }

    [Fact]
    public void Ipv4MappedIpv6_AndPorts_AreNormalized()
    {
        var r = Make("10.0.0.0/8");
        Assert.Equal("203.0.113.7", r.Resolve(IPAddress.Parse("::ffff:10.1.2.3"), "203.0.113.7:51234"));
        Assert.Equal("2001:db8::1", r.Resolve(IPAddress.Parse("10.1.2.3"), "[2001:db8::1]:443"));
    }

    [Fact]
    public void GarbageHop_FallsBackToLastKnownGoodHop()
    {
        var r = Make("private");
        Assert.Equal("10.0.0.3", r.Resolve(IPAddress.Parse("10.0.0.2"), "not-an-ip, 10.0.0.3"));
    }

    [Theory]
    [InlineData("10.0.0.0/33")]
    [InlineData("not-an-ip")]
    public void InvalidSpec_Throws(string spec)
    {
        Assert.Throws<FormatException>(() => ClientIpResolver.ParseTrustedProxies(spec));
    }
}
