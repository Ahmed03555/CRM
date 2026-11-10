using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Dashboard;

/// <summary>Home-page KPIs. <paramref name="OwnerId"/> scopes the numbers to one sales rep ("my dashboard").</summary>
public sealed record GetDashboardQuery(Guid? OwnerId = null) : IQuery<DashboardDto>;

public sealed record KpiDto(
    int OpenDeals,
    decimal OpenPipelineAmount,
    decimal WeightedPipelineAmount,
    decimal WonThisMonth,
    int WonDealsThisMonth,
    decimal WinRatePercent,
    int NewLeadsThisMonth,
    int OpenTickets,
    int BreachedTickets,
    int OverdueActivities);

public sealed record StageSummaryDto(string Stage, int Order, int Count, decimal Amount);

public sealed record MonthlyRevenueDto(int Year, int Month, decimal Won);

public sealed record LeadSourceDto(string Source, int Count);

public sealed record DashboardDto(
    KpiDto Kpis,
    List<StageSummaryDto> Pipeline,
    List<MonthlyRevenueDto> Revenue,
    List<LeadSourceDto> LeadSources,
    DateTime GeneratedAtUtc);
