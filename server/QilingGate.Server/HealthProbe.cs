namespace QilingGate.Server;

/// <summary>
/// Self-contained container health probe: <c>QilingGate.Server --healthcheck</c>.
/// The ASP.NET runtime base image ships without curl/wget, so the Dockerfile
/// HEALTHCHECK calls the server binary itself instead of an external tool.
/// </summary>
public static class HealthProbe
{
    public const string Flag = "--healthcheck";

    /// <summary>Maps the configured listen URL to a loopback /healthz URL reachable from inside the container.</summary>
    public static Uri BuildProbeUri(string? listenUrl)
    {
        var first = (listenUrl ?? "http://127.0.0.1:8080")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? "http://127.0.0.1:8080";

        // Wildcard hosts (0.0.0.0, [::], *, +) are not valid Uri hosts for * and +; normalize first.
        var normalized = first.Replace("://*", "://127.0.0.1").Replace("://+", "://127.0.0.1");
        var uri = new Uri(normalized);
        var host = uri.Host is "0.0.0.0" or "[::]" or "::" or "localhost" ? "127.0.0.1" : uri.Host;
        var builder = new UriBuilder(uri.Scheme, host, uri.Port, "/healthz");
        return builder.Uri;
    }

    public static async Task<int> RunAsync(string? listenUrl)
    {
        try
        {
            using var handler = new HttpClientHandler
            {
                // Probing our own loopback endpoint; a self-signed dev cert must not fail the probe.
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
            };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(3) };
            using var res = await http.GetAsync(BuildProbeUri(listenUrl));
            return res.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("healthcheck failed: " + ex.Message);
            return 1;
        }
    }
}
