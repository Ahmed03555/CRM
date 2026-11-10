using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Leads.GetLeads;

internal sealed class GetLeadsQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetLeadsQuery, PagedResult<LeadListItemDto>>
{
    public async Task<Result<PagedResult<LeadListItemDto>>> Handle(GetLeadsQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"leads:list:{request}",
            ct => Load(request, ct),
            TimeSpan.FromMinutes(1),
            [CacheTag.Leads],
            cancellationToken);

    private Task<PagedResult<LeadListItemDto>> Load(GetLeadsQuery request, CancellationToken ct)
    {
        var hasSearch = !string.IsNullOrWhiteSpace(request.Search);
        var pattern = hasSearch ? request.Search!.ToContainsPattern() : string.Empty;

        var query = db.Leads
            .WhereIf(hasSearch, l =>
                EF.Functions.Like(l.FirstName + " " + l.LastName, pattern, Like.Escape) ||
                (l.Email != null && EF.Functions.Like(l.Email, pattern, Like.Escape)) ||
                (l.CompanyName != null && EF.Functions.Like(l.CompanyName, pattern, Like.Escape)))
            .WhereIf(request.Status.HasValue, l => l.Status == request.Status)
            .WhereIf(request.Source.HasValue, l => l.Source == request.Source)
            .WhereIf(request.OwnerId.HasValue, l => l.OwnerId == request.OwnerId)
            .WhereIf(request.CampaignId.HasValue, l => l.CampaignId == request.CampaignId)
            .WhereIf(request.MinScore.HasValue, l => l.Score >= request.MinScore);

        return Sort(query, request.SortBy, request.SortDescending)
            .Select(l => new LeadListItemDto(
                l.Id, l.FirstName, l.LastName, l.Email, l.CompanyName, l.Source, l.Status, l.Score, l.OwnerId,
                db.Users.Where(u => u.Id == l.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                l.CreatedAtUtc))
            .ToPagedResultAsync(request.Page, request.PageSize, ct);
    }

    private static IQueryable<Lead> Sort(IQueryable<Lead> query, string? sortBy, bool descending) =>
        (sortBy?.ToLowerInvariant(), descending) switch
        {
            ("score", true) => query.OrderByDescending(l => l.Score).ThenByDescending(l => l.Id),
            ("score", false) => query.OrderBy(l => l.Score).ThenBy(l => l.Id),
            ("name", true) => query.OrderByDescending(l => l.LastName).ThenByDescending(l => l.Id),
            ("name", false) => query.OrderBy(l => l.LastName).ThenBy(l => l.Id),
            (_, false) => query.OrderBy(l => l.CreatedAtUtc).ThenBy(l => l.Id),
            _ => query.OrderByDescending(l => l.CreatedAtUtc).ThenByDescending(l => l.Id)
        };
}
