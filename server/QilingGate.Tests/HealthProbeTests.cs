using QilingGate.Server;
using Xunit;

namespace QilingGate.Tests;

public sealed class HealthProbeTests
{
    [Theory]
    [InlineData("http://0.0.0.0:8080", "http://127.0.0.1:8080/healthz")]
    [InlineData("http://+:9000", "http://127.0.0.1:9000/healthz")]
    [InlineData("http://*:9001", "http://127.0.0.1:9001/healthz")]
    [InlineData("http://[::]:8080", "http://127.0.0.1:8080/healthz")]
    [InlineData("http://localhost:8081", "http://127.0.0.1:8081/healthz")]
    [InlineData("http://127.0.0.1:18741;https://0.0.0.0:8443", "http://127.0.0.1:18741/healthz")]
    [InlineData(null, "http://127.0.0.1:8080/healthz")]
    public void BuildProbeUri_MapsListenUrlToLoopback(string? listen, string expected)
    {
        Assert.Equal(expected, HealthProbe.BuildProbeUri(listen).ToString());
    }

    [Fact]
    public async Task RunAsync_ReturnsNonZero_WhenNothingIsListening()
    {
        Assert.Equal(1, await HealthProbe.RunAsync("http://127.0.0.1:1"));
    }
}
