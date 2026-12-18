namespace QilingGate.Server;

/// <summary>
/// Reads configuration from environment variables. The project was renamed from QilingGate to
/// LingKey in 0.3.1: every setting is now <c>LINGKEY_*</c>, and the old <c>QILING_*</c> name is still
/// honoured as a fallback so existing deployments keep working without edits.
/// Lookup order: <c>LINGKEY_X</c>, then <c>QILING_X</c>, then the image default <c>LINGKEY_IMAGE_DEFAULT_X</c>.
/// </summary>
public static class EnvVars
{
    public const string Prefix = "LINGKEY_";
    public const string LegacyPrefix = "QILING_";
    /// <summary>Lowest-priority defaults baked into the container image (see deploy/Dockerfile).</summary>
    public const string ImageDefaultPrefix = "LINGKEY_IMAGE_DEFAULT_";

    public static string? Get(string key) => Get(key, Environment.GetEnvironmentVariable);

    public static string? Get(string key, Func<string, string?> lookup)
    {
        var v = Normalize(lookup(key));
        if (v is not null || !key.StartsWith(Prefix, StringComparison.Ordinal))
            return v;
        var name = key[Prefix.Length..];
        return Normalize(lookup(LegacyPrefix + name)) ?? Normalize(lookup(ImageDefaultPrefix + name));
    }

    /// <summary>True when any QILING_* variable is set, so startup can log a one-line rename hint.</summary>
    public static bool AnyLegacySet() =>
        Environment.GetEnvironmentVariables().Keys.Cast<object>()
            .Any(k => k.ToString()!.StartsWith(LegacyPrefix, StringComparison.Ordinal));

    private static string? Normalize(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
