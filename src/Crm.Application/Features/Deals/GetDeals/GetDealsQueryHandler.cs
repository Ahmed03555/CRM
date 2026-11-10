using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.GetDeals;

internal sealed class GetDealsQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetDealsQuery, PagedResult<DealListItemDto>>
{
    public async Task<Result<PagedResult<DealListItemDto>>> Handle(GetDealsQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"deals:list:{request}",
            ct => Load(request, ct),
            TimeSpan.FromMinutes(1),
            [CacheTag.Deals],
            cancellationToken);

    private Task<PagedResult<DealListItemDto>> Load(GetDealsQuery r, CancellationToken ct)
    {
        var hasSearch = !string.IsNullOrWhiteSpace(r.Search);
        var pattern = hasSearch ? r.Search!.ToContainsPattern() : string.Empty;

        var query = db.Deals
            .WhereIf(hasSearch, d => EF.Functions.Like(d.Title, pattern, Like.Escape))
            .WhereIf(r.PipelineId.HasValue, d => d.PipelineId == r.PipelineId)
            .WhereIf(r.StageId.HasValue, d => d.StageId == r.StageId)
            .WhereIf(r.Status.HasValue, d => d.Status == r.Status)
            .WhereIf(r.OwnerId.HasValue, d => d.OwnerId == r.OwnerId)
            .WhereIf(r.CompanyId.HasValue, d => d.CompanyId == r.CompanyId)
            .WhereIf(r.ContactId.HasValue, d => d.ContactId == r.ContactId)
            .WhereIf(r.MinAmount.HasValue, d => d.Amount >= r.MinAmount)
            .WhereIf(r.CloseDateFrom.HasValue, d => d.ExpectedCloseDate >= r.CloseDateFrom)
            .WhereIf(r.CloseDateTo.HasValue, d => d.ExpectedCloseDate <= r.CloseDateTo);

        return Sort(query, r.SortBy, r.SortDescending)
            .Select(d => new DealListItemDto(
                d.Id, d.Title, d.Amount, d.Currency, d.StageId, d.Stage!.Name, d.Status, d.Probability,
                d.CompanyId, db.Companies.Where(c => c.Id == d.CompanyId).Select(c => c.Name).FirstOrDefault(),
                d.OwnerId, db.Users.Where(u => u.Id == d.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                d.ExpectedCloseDate, d.CreatedAtUtc))
            .ToPagedResultAsync(r.Page, r.PageSize, ct);
    }

    private static IQueryable<Deal> Sort(IQueryable<Deal> query, string? sortBy, bool descending) =>
        (sortBy?.ToLowerInvariant(), descending) switch
        {
            ("amount", true) => query.OrderByDescending(d => d.Amount).ThenByDescending(d => d.Id),
            ("amount", false) => query.OrderBy(d => d.Amount).ThenBy(d => d.Id),
            ("closedate", true) => query.OrderByDescending(d => d.ExpectedCloseDate).ThenByDescending(d => d.Id),
            ("closedate", false) => query.OrderBy(d => d.ExpectedCloseDate).ThenBy(d => d.Id),
            ("title", true) => query.OrderByDescending(d => d.Title).ThenByDescending(d => d.Id),
            ("title", false) => query.OrderBy(d => d.Title).ThenBy(d => d.Id),
            (_, false) => query.OrderBy(d => d.CreatedAtUtc).ThenBy(d => d.Id),
            _ => query.OrderByDescending(d => d.CreatedAtUtc).ThenByDescending(d => d.Id)
        };
}
