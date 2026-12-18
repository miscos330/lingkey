using QilingGate.Server;
using Xunit;

namespace QilingGate.Tests;

public sealed class ServerOptionsTests
{
    private static ServerOptions Valid() => new()
    {
        PepperSpec = "base64:" + Convert.ToBase64String(new byte[32]),
        BootstrapAdminPassword = "Str0ng-Admin-Passw0rd",
    };

    [Fact]
    public void ValidConfiguration_HasNoStartupErrors()
    {
        Assert.Empty(Valid().ValidateForStartup());
    }

    [Fact]
    public void MissingPepper_RefusesToStartOutsideDevMode()
    {
        var opt = Valid();
        opt.PepperSpec = "";
        var errors = opt.ValidateForStartup();
        Assert.Single(errors);
        Assert.Contains("LINGKEY_PEPPER", errors[0]);

        opt.DevMode = true;
        Assert.Empty(opt.ValidateForStartup());
    }

    [Theory]
    [InlineData("utf8:replace-with-openssl-rand-base64-32-before-deploy")]
    [InlineData("utf8:REPLACE-WITH-at-least-16-chars-dev-secret")]
    [InlineData("utf8:change-me-change-me-change-me")]
    public void PlaceholderPepper_IsRejected(string pepper)
    {
        var opt = Valid();
        opt.PepperSpec = pepper;
        Assert.Contains(opt.ValidateForStartup(), e => e.Contains("LINGKEY_PEPPER"));
    }

    [Fact]
    public void PlaceholderSecrets_AreRejected()
    {
        var opt = Valid();
        opt.BootstrapAdminPassword = "replace-with-strong-admin-password";
        opt.StripeWebhookSecret = "whsec_change_me";
        var errors = opt.ValidateForStartup();
        Assert.Contains(errors, e => e.Contains("LINGKEY_ADMIN_PASSWORD"));
        Assert.Contains(errors, e => e.Contains("LINGKEY_STRIPE_WEBHOOK_SECRET"));
    }

    [Fact]
    public void EmptyAdminPassword_IsAllowed_BecauseOneIsGeneratedOnce()
    {
        var opt = Valid();
        opt.BootstrapAdminPassword = null;
        Assert.Empty(opt.ValidateForStartup());
    }

    [Fact]
    public void Cookies_AreSecureByDefault()
    {
        Assert.False(new ServerOptions().AllowInsecureCookies);
    }
}
