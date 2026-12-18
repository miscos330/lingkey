using System.Net;
using QilingGate.Server;
using Xunit;

namespace QilingGate.Tests;

public sealed class WebhookUrlPolicyTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.20.0.4")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("::1")]
    [InlineData("::")]
    [InlineData("fd00::1")]
    [InlineData("fe80::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("64:ff9b::a9fe:a9fe")]
    public void PrivateAndSpecialAddresses_AreNotPublic(string ip)
    {
        Assert.False(WebhookUrlPolicy.IsPublicAddress(IPAddress.Parse(ip)));
    }

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("8.8.8.8")]
    [InlineData("172.32.0.1")]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("::ffff:8.8.8.8")]
    public void PublicAddresses_ArePublic(string ip)
    {
        Assert.True(WebhookUrlPolicy.IsPublicAddress(IPAddress.Parse(ip)));
    }

    [Theory]
    [InlineData("https://hooks.example.com/qiling", null)]
    [InlineData("http://hooks.example.com/qiling", "webhook_url_must_use_https")]
    [InlineData("https://localhost/x", "webhook_url_private_address")]
    [InlineData("https://api.localhost/x", "webhook_url_private_address")]
    [InlineData("https://127.0.0.1/x", "webhook_url_private_address")]
    [InlineData("https://169.254.169.254/latest/meta-data", "webhook_url_private_address")]
    [InlineData("https://[::1]/x", "webhook_url_private_address")]
    [InlineData("https://user:pass@hooks.example.com/", "webhook_url_userinfo_not_allowed")]
    [InlineData("ftp://hooks.example.com/", "invalid_webhook_url_scheme")]
    [InlineData("not a url", "invalid_webhook_url_scheme")]
    public void Validate_DefaultPolicy(string url, string? expected)
    {
        Assert.Equal(expected, new WebhookUrlPolicy(false).Validate(url));
    }

    [Fact]
    public void Validate_AllowPrivate_PermitsInternalHttp()
    {
        var p = new WebhookUrlPolicy(true);
        Assert.Null(p.Validate("http://storefront:8090/hooks"));
        Assert.Null(p.Validate("http://127.0.0.1:9000/x"));
        Assert.Equal("invalid_webhook_url_scheme", p.Validate("file:///etc/passwd"));
    }

    [Fact]
    public async Task HttpClient_RefusesHostnamesResolvingToPrivateAddresses()
    {
        // "localhost" resolves to loopback; the connect-time check must block it even if URL validation was bypassed.
        using var http = new WebhookUrlPolicy(false).CreateHttpClient();
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("https://localhost:9/"));
        Assert.Contains("webhook_url_private_address", ex.ToString());
    }
}
