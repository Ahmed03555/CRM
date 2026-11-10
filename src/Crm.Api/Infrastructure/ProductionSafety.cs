using Crm.Infrastructure.Identity;

namespace Crm.Api.Infrastructure;

/// <summary>
/// Fail-fast guard: in Production the API refuses to start with insecure defaults
/// (sample JWT key, sample admin password). A misconfigured server never goes live silently.
/// </summary>
internal static class ProductionSafety
{
    private static readonly string[] WeakMarkers = ["change-me", "changeme", "replace", "local-dev", "example", "secret123"];

    public static void Validate(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!environment.IsProduction())
        {
            return;
        }

        var problems = new List<string>();

        var key = configuration[$"{JwtOptions.Section}:SigningKey"] ?? string.Empty;
        if (key.Length < 64 || WeakMarkers.Any(m => key.Contains(m, StringComparison.OrdinalIgnoreCase)))
        {
            problems.Add("Jwt:SigningKey must be a random secret of at least 64 characters.");
        }

        var adminPassword = configuration["Seed:AdminPassword"];
        if (adminPassword is null or "Admin123!" || adminPassword.Length < 12)
        {
            problems.Add("Seed:AdminPassword must be set to a strong password (12+ characters) — the sample one is public.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Refusing to start with insecure configuration:\n - " + string.Join("\n - ", problems));
        }
    }
}
