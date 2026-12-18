using System.Reflection;

namespace QilingGate.Server;

/// <summary>Single source of truth for the service version: &lt;Version&gt; in Directory.Build.props.</summary>
public static class BuildInfo
{
    public static readonly string Version =
        (typeof(BuildInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
