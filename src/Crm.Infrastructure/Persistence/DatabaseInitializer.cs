using Crm.Application.Abstractions.Services;
using Crm.Domain.Pipelines;
using Crm.Domain.Products;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Persistence;

/// <summary>
/// Waits for SQL Server, applies migrations (creating the database if needed) and seeds
/// reference data (admin user, default pipeline, sample products). Idempotent.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        await WaitForDatabaseAsync(db, logger, cancellationToken);

        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await SeedAsync(db, scope.ServiceProvider, cancellationToken);
        logger.LogInformation("Database is ready");
    }

    /// <summary>
    /// The SQL Server instance may still be starting (docker compose, Kubernetes) → retry with
    /// back-off for ~30 s, then fail with a message that says exactly what to do.
    /// We probe the server through the <c>master</c> database: the application database does not
    /// exist yet on a first run (SQL error 4060) and is created afterwards by migrate/EnsureCreated.
    /// </summary>
    private static async Task WaitForDatabaseAsync(ApplicationDbContext db, ILogger logger, CancellationToken ct)
    {
        var probe = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(db.Database.GetConnectionString())
        {
            InitialCatalog = "master",
            Pooling = false,
            ConnectTimeout = 5,
        };

        const int attempts = 6;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var connection = new Microsoft.Data.SqlClient.SqlConnection(probe.ConnectionString);
                await connection.OpenAsync(ct);
                return;
            }
            catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException or System.Net.Sockets.SocketException or TimeoutException)
            {
                if (attempt == attempts)
                {
                    throw new InvalidOperationException(
                        $"SQL Server is not reachable at '{probe.DataSource}' ({ex.Message}). Make sure the SQL Server service is running, " +
                        "the login can connect to it, and ConnectionStrings:Database points to it " +
                        "(e.g. Server=.\\SQLEXPRESS or (localdb)\\MSSQLLocalDB), " +
                        "or start one with: docker compose -f docker-compose.dev.yml up -d", ex);
                }

                logger.LogWarning("SQL Server at {Target} not reachable yet (attempt {Attempt}/{Attempts}): {Reason}", probe.DataSource, attempt, attempts, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2), ct);
            }
        }
    }

    private static async Task SeedAsync(ApplicationDbContext db, IServiceProvider services, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(ct))
        {
            var config = services.GetRequiredService<IConfiguration>();
            var hasher = services.GetRequiredService<IPasswordHasher>();
            var email = config["Seed:AdminEmail"] ?? "admin@crm.local";
            var password = config["Seed:AdminPassword"] ?? "Admin123!";
            db.Users.Add(User.Create(email, "System Administrator", hasher.Hash(password), UserRole.Admin, teamId: null));
        }

        if (!await db.Pipelines.AnyAsync(ct))
        {
            var pipeline = Pipeline.Create("New business", isDefault: true);
            pipeline.AddStage("Qualification", 10, StageType.Open);
            pipeline.AddStage("Needs analysis", 25, StageType.Open);
            pipeline.AddStage("Proposal", 50, StageType.Open);
            pipeline.AddStage("Negotiation", 75, StageType.Open);
            pipeline.AddStage("Won", 100, StageType.Won);
            pipeline.AddStage("Lost", 0, StageType.Lost);
            db.Pipelines.Add(pipeline);
        }

        if (!await db.Products.AnyAsync(ct))
        {
            db.Products.AddRange(
                Product.Create("CRM Starter (per seat / month)", "CRM-STARTER", "Core CRM features", 25, "USD"),
                Product.Create("CRM Enterprise (per seat / month)", "CRM-ENT", "All features + SSO + audit", 79, "USD"),
                Product.Create("Onboarding package", "SVC-ONBOARD", "Data migration and training", 2500, "USD"));
        }

        await db.SaveChangesAsync(ct);
    }
}
