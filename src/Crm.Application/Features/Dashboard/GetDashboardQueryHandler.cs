using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Dashboard;

/// <summary>
/// The dashboard is the heaviest screen: ~10 aggregates. They are independent, so they are
/// executed IN PARALLEL on separate pooled read contexts (read replica) and the whole result
/// is cached for 60 s. 1,000 users opening the dashboard → the database works once per minute.
/// </summary>
internal sealed class GetDashboardQueryHandler(IReadDbContextFactory factory, ICacheService cache, TimeProvider timeProvider)
    : IQueryHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<Result<DashboardDto>> Handle(GetDashboardQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"dashboard:{request.OwnerId?.ToString() ?? "all"}",
            ct => BuildAsync(request.OwnerId, ct),
            TimeSpan.FromSeconds(60),
            [CacheTag.Dashboard],
            cancellationToken);

    private async Task<DashboardDto> BuildAsync(Guid? ownerId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var yearAgo = monthStart.AddMonths(-11);

        var dealStatsTask = Run(db => Deals(db, ownerId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                OpenCount = g.Count(d => d.Status == DealStatus.Open),
                OpenAmount = g.Where(d => d.Status == DealStatus.Open).Sum(d => (decimal?)d.Amount) ?? 0,
                Weighted = g.Where(d => d.Status == DealStatus.Open).Sum(d => (decimal?)(d.Amount * d.Probability / 100m)) ?? 0,
                WonMonth = g.Where(d => d.Status == DealStatus.Won && d.ClosedAtUtc >= monthStart).Sum(d => (decimal?)d.Amount) ?? 0,
                WonMonthCount = g.Count(d => d.Status == DealStatus.Won && d.ClosedAtUtc >= monthStart),
                Won = g.Count(d => d.Status == DealStatus.Won),
                Lost = g.Count(d => d.Status == DealStatus.Lost)
            })
            .FirstOrDefaultAsync(ct), ct);

        var leadsTask = Run(db => db.Leads.Where(l => ownerId == null || l.OwnerId == ownerId)
            .CountAsync(l => l.CreatedAtUtc >= monthStart, ct), ct);

        var ticketsTask = Run(db => db.Tickets
            .Where(t => t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved)
            .GroupBy(_ => 1)
            .Select(g => new { Open = g.Count(), Breached = g.Count(t => t.SlaDueAtUtc < now) })
            .FirstOrDefaultAsync(ct), ct);

        var overdueTask = Run(db => db.Activities
            .Where(a => ownerId == null || a.AssignedToId == ownerId)
            .CountAsync(a => a.CompletedAtUtc == null && a.DueAtUtc < now, ct), ct);

        var pipelineTask = Run(db => Deals(db, ownerId)
            .Where(d => d.Status == DealStatus.Open && db.Pipelines.Any(p => p.Id == d.PipelineId && p.IsDefault))
            .GroupBy(d => new { d.Stage!.Name, d.Stage.Order })
            .OrderBy(g => g.Key.Order) // order on the group key: SQL can't sort by a DTO constructor
            .Select(g => new StageSummaryDto(g.Key.Name, g.Key.Order, g.Count(), g.Sum(d => d.Amount)))
            .ToListAsync(ct), ct);

        var revenueTask = Run(db => Deals(db, ownerId)
            .Where(d => d.Status == DealStatus.Won && d.ClosedAtUtc >= yearAgo)
            .GroupBy(d => new { d.ClosedAtUtc!.Value.Year, d.ClosedAtUtc.Value.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new MonthlyRevenueDto(g.Key.Year, g.Key.Month, g.Sum(d => d.Amount)))
            .ToListAsync(ct), ct);

        var sourcesTask = Run(db => db.Leads
            .Where(l => ownerId == null || l.OwnerId == ownerId)
            .GroupBy(l => l.Source)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct), ct);

        await Task.WhenAll(dealStatsTask, leadsTask, ticketsTask, overdueTask, pipelineTask, revenueTask, sourcesTask);

        var deals = dealStatsTask.Result;
        var closed = (deals?.Won ?? 0) + (deals?.Lost ?? 0);
        var kpis = new KpiDto(
            deals?.OpenCount ?? 0,
            deals?.OpenAmount ?? 0,
            Math.Round(deals?.Weighted ?? 0, 2),
            deals?.WonMonth ?? 0,
            deals?.WonMonthCount ?? 0,
            closed == 0 ? 0 : Math.Round(100m * deals!.Won / closed, 1),
            leadsTask.Result,
            ticketsTask.Result?.Open ?? 0,
            ticketsTask.Result?.Breached ?? 0,
            overdueTask.Result);

        return new DashboardDto(
            kpis,
            pipelineTask.Result,
            revenueTask.Result,
            sourcesTask.Result.Select(s => new LeadSourceDto(s.Key.ToString(), s.Count)).OrderByDescending(s => s.Count).ToList(),
            now);
    }

    private static IQueryable<Deal> Deals(IReadDbContext db, Guid? ownerId) =>
        db.Deals.Where(d => ownerId == null || d.OwnerId == ownerId);

    private async Task<T> Run<T>(Func<IReadDbContext, Task<T>> query, CancellationToken ct)
    {
        await using var db = factory.Create();
        ct.ThrowIfCancellationRequested();
        return await query(db);
    }
}
