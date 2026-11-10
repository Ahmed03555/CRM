using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Companies.GetCompanyById;

internal sealed class GetCompanyByIdQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetCompanyByIdQuery, CompanyDetailsDto>
{
    public async Task<Result<CompanyDetailsDto>> Handle(GetCompanyByIdQuery request, CancellationToken cancellationToken)
    {
        var company = await cache.GetOrCreateAsync(
            $"companies:{request.Id}",
            ct => Load(request.Id, ct),
            TimeSpan.FromMinutes(5),
            [CacheTag.Companies],
            cancellationToken);

        return company is null ? CompanyErrors.NotFound(request.Id) : company;
    }

    /// <summary>
    /// ONE SQL round-trip: owner name, contact count and open-deal aggregates are
    /// correlated sub-queries in the same statement instead of 4 separate queries.
    /// </summary>
    private Task<CompanyDetailsDto?> Load(Guid id, CancellationToken ct) =>
        db.Companies
            .Where(c => c.Id == id)
            .Select(c => new CompanyDetailsDto(
                c.Id, c.Name, c.Domain, c.Industry, c.EmployeeCount, c.AnnualRevenue, c.Phone, c.Website, c.Address,
                c.OwnerId,
                db.Users.Where(u => u.Id == c.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                c.LogoUrl, c.Tags,
                c.Contacts.Count(),
                db.Deals.Count(d => d.CompanyId == c.Id && d.Status == DealStatus.Open),
                db.Deals.Where(d => d.CompanyId == c.Id && d.Status == DealStatus.Open).Sum(d => (decimal?)d.Amount) ?? 0,
                c.CreatedAtUtc, c.UpdatedAtUtc))
            .FirstOrDefaultAsync(ct);
}
