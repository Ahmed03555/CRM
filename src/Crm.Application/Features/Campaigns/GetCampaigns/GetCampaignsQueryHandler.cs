using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Crm.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Campaigns.GetCampaigns;

internal sealed class GetCampaignsQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetCampaignsQuery, PagedResult<CampaignDto>>
{
    public async Task<Result<PagedResult<CampaignDto>>> Handle(GetCampaignsQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"campaigns:list:{request}",
            ct => Load(request, ct),
            TimeSpan.FromMinutes(5),
            [CacheTag.Campaigns],
            cancellationToken);

    /// <summary>
    /// Lead counts and won revenue are aggregated in SQL per campaign row (index on leads.campaign_id),
    /// then the ratios are computed in memory for just the one page.
    /// </summary>
    private async Task<PagedResult<CampaignDto>> Load(GetCampaignsQuery request, CancellationToken ct)
    {
        var page = await db.Campaigns
            .WhereIf(request.Status.HasValue, c => c.Status == request.Status)
            .OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id, c.Name, c.Type, c.Status, c.StartDate, c.EndDate, c.Budget, c.ActualCost, c.ExpectedRevenue, c.OwnerId,
                Leads = db.Leads.Count(l => l.CampaignId == c.Id),
                Converted = db.Leads.Count(l => l.CampaignId == c.Id && l.Status == LeadStatus.Converted),
                Won = db.Deals
                    .Where(d => d.Status == DealStatus.Won && db.Leads.Any(l => l.CampaignId == c.Id && l.ConvertedDealId == d.Id))
                    .Sum(d => (decimal?)d.Amount) ?? 0
            })
            .ToPagedResultAsync(request.Page, request.PageSize, ct);

        var items = page.Items.Select(c => new CampaignDto(
            c.Id, c.Name, c.Type, c.Status, c.StartDate, c.EndDate, c.Budget, c.ActualCost, c.ExpectedRevenue, c.OwnerId,
            c.Leads, c.Converted, c.Won,
            c.Leads == 0 ? null : Math.Round(c.ActualCost / c.Leads, 2),
            c.ActualCost == 0 ? null : Math.Round((c.Won - c.ActualCost) / c.ActualCost * 100, 1))).ToList();

        return new PagedResult<CampaignDto>(items, page.Page, page.PageSize, page.TotalCount);
    }
}
