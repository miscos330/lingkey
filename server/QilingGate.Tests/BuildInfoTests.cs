using System.Text.Json;
using QilingGate.Server;
using Xunit;

namespace QilingGate.Tests;

public sealed class BuildInfoTests
{
    [Fact]
    public void Version_ComesFromAssembly_AndMatchesOpenApi()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+", BuildInfo.Version);
        Assert.DoesNotContain("+", BuildInfo.Version);
        using var doc = JsonDocument.Parse(OpenApiDocumentBuilder.Json);
        Assert.Equal(BuildInfo.Version, doc.RootElement.GetProperty("info").GetProperty("version").GetString());
    }
}
