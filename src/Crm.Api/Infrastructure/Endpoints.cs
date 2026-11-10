using System.Reflection;

namespace Crm.Api.Infrastructure;

/// <summary>Each feature registers its routes in its own class (open/closed: adding a feature = adding a file).</summary>
public interface IEndpointGroup
{
    void Map(IEndpointRouteBuilder app);
}

public static class EndpointRegistration
{
    public static WebApplication MapEndpointGroups(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization().RequireRateLimiting(RateLimitPolicies.PerUser);

        var groups = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IEndpointGroup).IsAssignableFrom(t))
            .Select(Activator.CreateInstance)
            .Cast<IEndpointGroup>();

        foreach (var group in groups)
        {
            group.Map(api);
        }

        return app;
    }
}

public static class Policies
{
    public const string Admin = "admin";
    public const string Managers = "managers";
    public const string Sales = "sales";
    public const string Support = "support";
}

public static class RateLimitPolicies
{
    public const string PerUser = "per-user";
    public const string Auth = "auth";
}
