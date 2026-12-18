using QilingGate.Domain;

namespace QilingGate.Server;

public sealed class ServerOptions
{
    public string ListenUrl { get; set; } = "http://127.0.0.1:8080";
    public string StorageProvider { get; set; } = "sqlite"; // sqlite | postgres
    public string SqlitePath { get; set; } = "data/qiling-gate.db";
    public string? PostgresConnectionString { get; set; }

    /// <summary>Explicitly prefixed pepper: base64:..., hex:..., or utf8:...</summary>
    public string PepperSpec { get; set; } = string.Empty;

    public string SignerProvider { get; set; } = "local"; // local | vault
    public string KeyringPath { get; set; } = "data/signing-keys.json";
    public string? VaultAddress { get; set; }
    public string? VaultToken { get; set; }
    public string VaultKeyName { get; set; } = "qiling-gate-ed25519";
    public string VaultMount { get; set; } = "transit";

    public string DefaultTenantSlug { get; set; } = "default";
    public string DefaultTenantName { get; set; } = "Default Workspace";
    public string? BootstrapAdminUser { get; set; } = "admin";
    public string? BootstrapAdminPassword { get; set; }

    public string? InboundProvisionWebhookSecret { get; set; }
    public string? StripeWebhookSecret { get; set; }
    public string? MetricsBearerToken { get; set; }
    /// <summary>Allow outbound webhooks to http:// and private/loopback addresses (SSRF risk). Default: false.</summary>
    public bool WebhookAllowPrivateNetworks { get; set; } = false;
    /// <summary>Comma-separated IPs/CIDRs (or "loopback" / "private") whose X-Forwarded-For is trusted.</summary>
    public string? TrustedProxies { get; set; }
    /// <summary>Optional single-value client IP header set by a trusted edge, e.g. CF-Connecting-IP or X-Real-IP.</summary>
    public string? ClientIpHeader { get; set; }
    public int RateLimitAuthPerMinute { get; set; } = 30;
    public int RateLimitPublicPerMinute { get; set; } = 180;

    public int NotBeforeLeewaySeconds { get; set; } = TimePolicy.DefaultNotBeforeLeewaySeconds;
    public int MaxClockSkewSeconds { get; set; } = TimePolicy.DefaultMaxClockSkewSeconds;
    public int ChallengeTtlSeconds { get; set; } = 120;
    public int RefreshReplayGraceSeconds { get; set; } = TimePolicy.DefaultRefreshReplayGraceSeconds;
    public int AdminSessionTtlSeconds { get; set; } = 28_800; // 8 hours
    public int AdminStepUpTtlSeconds { get; set; } = TimePolicy.DefaultStepUpTtlSeconds; // 10 min (clamped 1..30 min)
    public int SignerCacheTtlSeconds { get; set; } = 300;
    public int SignerNegativeCacheTtlSeconds { get; set; } = 60;
    public bool StrictEpochBumpOnRefreshReplay { get; set; } = false;
    public bool AllowInsecureCookies { get; set; } = false; // Only true in dev mode or when explicitly enabled

    /// <summary>
    /// Development mode relaxes startup checks: an ephemeral pepper may be generated and
    /// insecure (non-TLS) admin cookies are allowed by default. Never enable in production.
    /// </summary>
    public bool DevMode { get; set; } = false;

    public static ServerOptions FromEnvironment()
    {
        var devMode = EnvBool("LINGKEY_DEV_MODE", false);
        var opt = new ServerOptions
        {
            DevMode = devMode,
            ListenUrl = Env("LINGKEY_LISTEN_URL") ?? "http://127.0.0.1:8080",
            StorageProvider = (Env("LINGKEY_STORAGE") ?? "sqlite").ToLowerInvariant(),
            SqlitePath = Env("LINGKEY_SQLITE_PATH") ?? "data/qiling-gate.db",
            PostgresConnectionString = Env("LINGKEY_POSTGRES_DSN"),
            PepperSpec = Env("LINGKEY_PEPPER") ?? string.Empty,
            SignerProvider = (Env("LINGKEY_SIGNER") ?? "local").ToLowerInvariant(),
            KeyringPath = Env("LINGKEY_KEYRING_PATH") ?? "data/signing-keys.json",
            VaultAddress = Env("LINGKEY_VAULT_ADDR"),
            VaultToken = Env("LINGKEY_VAULT_TOKEN"),
            VaultKeyName = Env("LINGKEY_VAULT_KEY") ?? "qiling-gate-ed25519",
            VaultMount = Env("LINGKEY_VAULT_MOUNT") ?? "transit",
            DefaultTenantSlug = Env("LINGKEY_TENANT_SLUG") ?? "default",
            DefaultTenantName = Env("LINGKEY_TENANT_NAME") ?? "Default Workspace",
            BootstrapAdminUser = Env("LINGKEY_ADMIN_USER") ?? "admin",
            BootstrapAdminPassword = Env("LINGKEY_ADMIN_PASSWORD"),
            InboundProvisionWebhookSecret = Env("LINGKEY_PROVISION_WEBHOOK_SECRET"),
            StripeWebhookSecret = Env("LINGKEY_STRIPE_WEBHOOK_SECRET"),
            MetricsBearerToken = Env("LINGKEY_METRICS_TOKEN"),
            WebhookAllowPrivateNetworks = EnvBool("LINGKEY_WEBHOOK_ALLOW_PRIVATE_NETWORKS", false),
            TrustedProxies = Env("LINGKEY_TRUSTED_PROXIES"),
            ClientIpHeader = Env("LINGKEY_CLIENT_IP_HEADER"),
            RateLimitAuthPerMinute = Math.Clamp(EnvInt("LINGKEY_RATE_LIMIT_AUTH_PER_MIN", 30), 5, 10_000),
            RateLimitPublicPerMinute = Math.Clamp(EnvInt("LINGKEY_RATE_LIMIT_PUBLIC_PER_MIN", 180), 10, 100_000),
            NotBeforeLeewaySeconds = EnvInt("LINGKEY_NBF_LEEWAY_SECONDS", TimePolicy.DefaultNotBeforeLeewaySeconds),
            MaxClockSkewSeconds = EnvInt("LINGKEY_MAX_CLOCK_SKEW_SECONDS", TimePolicy.DefaultMaxClockSkewSeconds),
            ChallengeTtlSeconds = Math.Clamp(EnvInt("LINGKEY_CHALLENGE_TTL_SECONDS", 120), 30, 600),
            RefreshReplayGraceSeconds = Math.Clamp(EnvInt("LINGKEY_REFRESH_REPLAY_GRACE_SECONDS", TimePolicy.DefaultRefreshReplayGraceSeconds), 0, 60),
            AdminSessionTtlSeconds = Math.Clamp(EnvInt("LINGKEY_ADMIN_SESSION_TTL_SECONDS", 28_800), 300, 86_400),
            AdminStepUpTtlSeconds = TimePolicy.ClampStepUpTtl(EnvInt("LINGKEY_ADMIN_STEPUP_TTL_SECONDS", TimePolicy.DefaultStepUpTtlSeconds)),
            StrictEpochBumpOnRefreshReplay = EnvBool("LINGKEY_STRICT_EPOCH_BUMP_ON_REPLAY", false),
            AllowInsecureCookies = EnvBool("LINGKEY_ALLOW_INSECURE_COOKIES", devMode),
        };
        return opt;
    }

    private static readonly string[] PlaceholderMarkers =
    {
        "replace-with", "replace_with", "change-me", "change_me", "changeme", "your-secret", "example-secret",
    };

    /// <summary>True when a configured secret still contains a template placeholder from the docs or .env.example.</summary>
    public static bool LooksLikePlaceholder(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        PlaceholderMarkers.Any(m => value.Contains(m, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Returns human-readable configuration errors that must stop the server from starting.
    /// Outside dev mode a missing or placeholder pepper would silently make every stored
    /// license-key hash and the encrypted signing keyring unusable after the next restart.
    /// </summary>
    public IReadOnlyList<string> ValidateForStartup()
    {
        var errors = new List<string>();
        if (DevMode) return errors;

        if (string.IsNullOrWhiteSpace(PepperSpec))
            errors.Add("LINGKEY_PEPPER is not set. Generate one with `openssl rand -base64 32` and set LINGKEY_PEPPER=base64:<value>. " +
                       "Back it up: losing it makes every license key and the signing keyring unrecoverable. " +
                       "(For local experiments only, set LINGKEY_DEV_MODE=true to use an ephemeral pepper.)");
        else if (LooksLikePlaceholder(PepperSpec))
            errors.Add("LINGKEY_PEPPER still contains the placeholder value from the example config. Replace it with a real secret (`openssl rand -base64 32`).");

        if (LooksLikePlaceholder(BootstrapAdminPassword))
            errors.Add("LINGKEY_ADMIN_PASSWORD still contains the placeholder value from the example config. Set a strong password, or leave it empty to have one generated and printed once in the log.");

        if (!string.IsNullOrWhiteSpace(InboundProvisionWebhookSecret) && LooksLikePlaceholder(InboundProvisionWebhookSecret))
            errors.Add("LINGKEY_PROVISION_WEBHOOK_SECRET still contains a placeholder value.");
        if (!string.IsNullOrWhiteSpace(StripeWebhookSecret) && LooksLikePlaceholder(StripeWebhookSecret))
            errors.Add("LINGKEY_STRIPE_WEBHOOK_SECRET still contains a placeholder value.");
        if (!string.IsNullOrWhiteSpace(MetricsBearerToken) && LooksLikePlaceholder(MetricsBearerToken))
            errors.Add("LINGKEY_METRICS_TOKEN still contains a placeholder value.");

        return errors;
    }

    private static string? Env(string key) => EnvVars.Get(key);

    private static int EnvInt(string key, int fallback) =>
        int.TryParse(Env(key), out var n) ? n : fallback;

    private static bool EnvBool(string key, bool fallback) =>
        bool.TryParse(Env(key), out var b) ? b : fallback;
}
