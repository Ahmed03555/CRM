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
/// Applies migrations, creates the extra SQL indexes EF cannot express, and seeds
/// reference data (admin user, default pipeline, sample products). Idempotent.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Expression indexes for "first last" name search (trigram on the concatenation).</summary>
    private static readonly string[] SqlIndexes =
    [
        "CREATE INDEX IF NOT EXISTS ix_contacts_full_name_trgm ON contacts USING gin ((first_name || ' ' || last_name) gin_trgm_ops)",
        "CREATE INDEX IF NOT EXISTS ix_leads_full_name_trgm ON leads USING gin ((first_name || ' ' || last_name) gin_trgm_ops)"
    ];

    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        foreach (var sql in SqlIndexes)
        {
            await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        }

        await SeedAsync(db, scope.ServiceProvider, cancellationToken);
        logger.LogInformation("Database is ready");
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
