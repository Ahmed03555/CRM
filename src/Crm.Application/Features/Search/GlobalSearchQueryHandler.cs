using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Search;

internal sealed class GlobalSearchQueryHandler(IReadDbContextFactory factory, ICacheService cache)
    : IQueryHandler<GlobalSearchQuery, GlobalSearchResultDto>
{
    public async Task<Result<GlobalSearchResultDto>> Handle(GlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Term.Trim().ToLowerInvariant();

        // Popular prefixes ("ah", "acm") are hit by many users → short shared cache.
        return await cache.GetOrCreateAsync(
            $"search:{request.Limit}:{term}",
            ct => SearchAsync(term, request.Limit, ct),
            TimeSpan.FromSeconds(30),
            [CacheTag.Search],
            cancellationToken);
    }

    /// <summary>Five independent index-backed queries executed IN PARALLEL (one pooled context each).</summary>
    private async Task<GlobalSearchResultDto> SearchAsync(string term, int limit, CancellationToken ct)
    {
        var pattern = term.ToContainsPattern();

        var results = await Task.WhenAll(
            QueryAsync(db => db.Contacts
                .Where(c => EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern) || (c.Email != null && EF.Functions.ILike(c.Email, pattern)))
                .OrderBy(c => c.LastName).Take(limit)
                .Select(c => new SearchHitDto(c.Id, "contact", c.FirstName + " " + c.LastName, c.Email, "/contacts/" + c.Id)), ct),
            QueryAsync(db => db.Companies
                .Where(c => EF.Functions.ILike(c.Name, pattern) || (c.Domain != null && EF.Functions.ILike(c.Domain, pattern)))
                .OrderBy(c => c.Name).Take(limit)
                .Select(c => new SearchHitDto(c.Id, "company", c.Name, c.Domain, "/companies/" + c.Id)), ct),
            QueryAsync(db => db.Deals
                .Where(d => EF.Functions.ILike(d.Title, pattern))
                .OrderByDescending(d => d.Amount).Take(limit)
                .Select(d => new SearchHitDto(d.Id, "deal", d.Title, d.Currency + " " + d.Amount, "/deals/" + d.Id)), ct),
            QueryAsync(db => db.Leads
                .Where(l => EF.Functions.ILike(l.FirstName + " " + l.LastName, pattern) || (l.CompanyName != null && EF.Functions.ILike(l.CompanyName, pattern)))
                .OrderByDescending(l => l.Score).Take(limit)
                .Select(l => new SearchHitDto(l.Id, "lead", l.FirstName + " " + l.LastName, l.CompanyName, "/leads/" + l.Id)), ct),
            QueryAsync(db => db.Tickets
                .Where(t => EF.Functions.ILike(t.Subject, pattern))
                .OrderByDescending(t => t.Id).Take(limit)
                .Select(t => new SearchHitDto(t.Id, "ticket", t.Subject, "TCK-" + t.Number, "/tickets/" + t.Id)), ct));

        return new GlobalSearchResultDto(term, results.SelectMany(r => r).ToList());
    }

    private async Task<List<SearchHitDto>> QueryAsync(Func<IReadDbContext, IQueryable<SearchHitDto>> build, CancellationToken ct)
    {
        await using var db = factory.Create();
        return await build(db).ToListAsync(ct);
    }
}
