using Hangfire.Dashboard;

namespace Crm.Api.Infrastructure;

/// <summary>The job dashboard is visible to administrators only.</summary>
internal sealed class HangfireDashboardAuthorization : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) =>
        context.GetHttpContext().User.IsInRole(nameof(Domain.Users.UserRole.Admin));
}
