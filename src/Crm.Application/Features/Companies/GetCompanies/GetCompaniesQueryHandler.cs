using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Companies.GetCompanies;

internal sealed class GetCompaniesQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetCompaniesQuery, PagedResult<CompanyListItemDto>>
{
    public async Task<Result<PagedResult<CompanyListItemDto>>> Handle(GetCompaniesQuery request, CancellationToken cancellationToken)
    {
        // The query record is a value type-like record → its ToString() is a stable cache key per filter combination.
        var page = await cache.GetOrCreateAsync(
            $"companies:list:{request}",
            ct => Load(request, ct),
            TimeSpan.FromMinutes(2),
            [CacheTag.Companies],
            cancellationToken);

        return page;
    }

    private Task<PagedResult<CompanyListItemDto>> Load(GetCompaniesQuery request, CancellationToken ct)
    {
        var hasSearch = !string.IsNullOrWhiteSpace(request.Search);
        var pattern = hasSearch ? request.Search!.ToContainsPattern() : string.Empty;
        var tag = request.Tag?.Trim().ToLowerInvariant();

        var query = db.Companies
            // ILIKE '%term%' is served by the pg_trgm GIN index on name / domain.
            .WhereIf(hasSearch, c => EF.Functions.Like(c.Name, pattern, Like.Escape) || (c.Domain != null && EF.Functions.Like(c.Domain, pattern, Like.Escape)))
            .WhereIf(!string.IsNullOrWhiteSpace(request.Industry), c => c.Industry == request.Industry)
            .WhereIf(request.OwnerId.HasValue, c => c.OwnerId == request.OwnerId)
            // tags @> ARRAY['vip'] uses the GIN index on the text[] column.
            .WhereIf(!string.IsNullOrEmpty(tag), c => c.Tags.Contains(tag!));

        query = Sort(query, request.SortBy, request.SortDescending);

        return query
            .Select(c => new CompanyListItemDto(
                c.Id, c.Name, c.Domain, c.Industry, c.EmployeeCount, c.OwnerId,
                db.Users.Where(u => u.Id == c.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                c.Contacts.Count(),
                c.LogoUrl, c.Tags, c.CreatedAtUtc))
            .ToPagedResultAsync(request.Page, request.PageSize, ct);
    }

    private static IQueryable<Company> Sort(IQueryable<Company> query, string? sortBy, bool descending) =>
        (sortBy?.ToLowerInvariant(), descending) switch
        {
            ("createdat", false) => query.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id),
            ("createdat", true) => query.OrderByDescending(c => c.CreatedAtUtc).ThenBy(c => c.Id),
            ("employees", false) => query.OrderBy(c => c.EmployeeCount).ThenBy(c => c.Id),
            ("employees", true) => query.OrderByDescending(c => c.EmployeeCount).ThenBy(c => c.Id),
            (_, true) => query.OrderByDescending(c => c.Name).ThenBy(c => c.Id),
            _ => query.OrderBy(c => c.Name).ThenBy(c => c.Id)
        };
}
