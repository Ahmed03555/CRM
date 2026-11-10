using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace Crm.IntegrationTests;

/// <summary>
/// Boots the REAL API against throw-away SQL Server + Redis containers (Testcontainers),
/// so tests exercise the actual SQL, indexes, cache and pipeline — no in-memory fakes.
/// </summary>
public sealed class CrmApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public const string AdminEmail = "admin@crm.test";
    public const string AdminPassword = "Admin123!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", _sqlServer.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Database:InitializeOnStartup", "true");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-that-is-long-enough-1234567890");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "1000"); // many logins per test run
        builder.UseSetting("Storage:RootPath", Path.Combine(Path.GetTempPath(), "crm-tests-storage"));
    }

    public async Task InitializeAsync()
    {
        // Independent containers → start them in parallel.
        await Task.WhenAll(_sqlServer.StartAsync(), _redis.StartAsync());
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_sqlServer.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }
}
