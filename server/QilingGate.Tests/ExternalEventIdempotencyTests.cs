using System.Security.Cryptography;
using QilingGate.Domain;
using QilingGate.Storage;
using Xunit;

namespace QilingGate.Tests;

public sealed class ExternalEventIdempotencyTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "qg_idem_" + Guid.NewGuid().ToString("N"));

    public ExternalEventIdempotencyTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* ignore temp cleanup races */ }
    }

    private static License NewLicense(KeyHasher hasher, Tenant tenant, Product prod, long now)
    {
        var (plain, prefix) = KeyHasher.GenerateLicenseKey("QG");
        return new License(RelationalGateStore.NewId("lic"), tenant.Id, prod.Id, hasher.HashLicenseKey(plain), prefix,
            "stripe", LicenseStatus.Active, 1, 300, 60, 1, null, "{}", now, now);
    }

    [Fact]
    public async Task SameEvent_IssuesExactlyOneLicense_EvenConcurrently()
    {
        var store = new SqliteGateStore(Path.Combine(_dir, "a.db"));
        await store.InitializeAsync();
        var hasher = KeyHasher.FromConfig("base64:" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        const long now = 1_780_000_000;
        var tenant = await store.EnsureTenantAsync("acme", "Acme", now);
        var prod = await store.CreateProductAsync(new Product(RelationalGateStore.NewId("prd"), tenant.Id, "app", "App",
            1, 300, 60, Array.Empty<string>(), false, now, now));

        var first = await store.CreateLicenseOnceAsync(NewLicense(hasher, tenant, prod, now), "stripe", "evt_1");
        Assert.True(first.Created);

        var retry = await store.CreateLicenseOnceAsync(NewLicense(hasher, tenant, prod, now), "stripe", "evt_1");
        Assert.False(retry.Created);
        Assert.Equal(first.License.Id, retry.License.Id);

        var concurrent = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => store.CreateLicenseOnceAsync(NewLicense(hasher, tenant, prod, now), "stripe", "evt_2")));
        Assert.Single(concurrent, r => r.Created);
        Assert.Single(concurrent.Select(r => r.License.Id).Distinct());

        // Different event ids and different providers are independent
        Assert.True((await store.CreateLicenseOnceAsync(NewLicense(hasher, tenant, prod, now), "stripe", "evt_3")).Created);
        Assert.True((await store.CreateLicenseOnceAsync(NewLicense(hasher, tenant, prod, now), "other", "evt_1")).Created);

        var all = await store.ListLicensesAsync(tenant.Id);
        Assert.Equal(4, all.Count);
    }

    [Fact]
    public async Task Initialize_IsIdempotent_AndRecordsAllMigrations()
    {
        var path = Path.Combine(_dir, "b.db");
        var store = new SqliteGateStore(path);
        await store.InitializeAsync();
        await store.InitializeAsync();

        await using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path}");
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT version FROM schema_migrations ORDER BY version";
        var versions = new List<string>();
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) versions.Add(r.GetString(0));
        Assert.Equal(new[] { "001_initial", "002_external_events" }, versions);
    }
}
