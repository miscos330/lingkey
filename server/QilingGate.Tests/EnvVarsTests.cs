using QilingGate.Server;
using Xunit;

namespace QilingGate.Tests;

public sealed class EnvVarsTests
{
    private static Func<string, string?> From(Dictionary<string, string> env) =>
        k => env.TryGetValue(k, out var v) ? v : null;

    [Fact]
    public void NewName_IsRead()
    {
        Assert.Equal("x", EnvVars.Get("LINGKEY_PEPPER", From(new() { ["LINGKEY_PEPPER"] = " x " })));
    }

    [Fact]
    public void LegacyName_IsUsedAsFallback()
    {
        Assert.Equal("old", EnvVars.Get("LINGKEY_PEPPER", From(new() { ["QILING_PEPPER"] = "old" })));
    }

    [Fact]
    public void NewName_WinsOverLegacy()
    {
        var env = From(new() { ["LINGKEY_PEPPER"] = "new", ["QILING_PEPPER"] = "old" });
        Assert.Equal("new", EnvVars.Get("LINGKEY_PEPPER", env));
    }

    [Fact]
    public void BlankNewName_FallsBackToLegacy()
    {
        var env = From(new() { ["LINGKEY_STORAGE"] = "  ", ["QILING_STORAGE"] = "postgres" });
        Assert.Equal("postgres", EnvVars.Get("LINGKEY_STORAGE", env));
    }

    [Fact]
    public void Missing_IsNull()
    {
        Assert.Null(EnvVars.Get("LINGKEY_PEPPER", From(new())));
    }

    [Fact]
    public void ImageDefault_IsLowestPriority()
    {
        var onlyDefault = From(new() { ["LINGKEY_IMAGE_DEFAULT_STORAGE"] = "sqlite" });
        Assert.Equal("sqlite", EnvVars.Get("LINGKEY_STORAGE", onlyDefault));

        var legacy = From(new() { ["LINGKEY_IMAGE_DEFAULT_STORAGE"] = "sqlite", ["QILING_STORAGE"] = "postgres" });
        Assert.Equal("postgres", EnvVars.Get("LINGKEY_STORAGE", legacy));
    }
}
