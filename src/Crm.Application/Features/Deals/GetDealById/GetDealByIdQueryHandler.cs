using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.GetDealById;

internal sealed class GetDealByIdQueryHandler(IReadDbContext db, ICacheService cache) : IQueryHandler<GetDealByIdQuery, DealDetailsDto>
{
    public async Task<Result<DealDetailsDto>> Handle(GetDealByIdQuery request, CancellationToken cancellationToken)
    {
        var deal = await cache.GetOrCreateAsync(
            $"deals:{request.Id}",
            ct => Load(request.Id, ct),
            TimeSpan.FromMinutes(5),
            [CacheTag.Deals],
            cancellationToken);

        return deal is null ? DealErrors.NotFound(request.Id) : deal;
    }

    /// <summary>
    /// Header + line items in one projection; AsSplitQuery avoids the cartesian
    /// explosion a single JOIN would produce for the collection.
    /// </summary>
    private Task<DealDetailsDto?> Load(Guid id, CancellationToken ct) =>
        db.Deals
            .Where(d => d.Id == id)
            .Select(d => new DealDetailsDto(
                d.Id, d.Title, d.Amount, d.Currency, d.PipelineId, d.StageId, d.Stage!.Name, d.Status, d.Probability,
                d.CompanyId, db.Companies.Where(c => c.Id == d.CompanyId).Select(c => c.Name).FirstOrDefault(),
                d.ContactId, db.Contacts.Where(c => c.Id == d.ContactId).Select(c => c.FirstName + " " + c.LastName).FirstOrDefault(),
                d.OwnerId, db.Users.Where(u => u.Id == d.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                d.ExpectedCloseDate, d.LostReason, d.ClosedAtUtc, d.Tags,
                d.LineItems.Select(i => new DealLineItemDto(i.Id, i.ProductId, i.ProductName, i.Quantity, i.UnitPrice, i.DiscountPercent,
                    Math.Round(i.Quantity * i.UnitPrice * (1 - i.DiscountPercent / 100m), 2))).ToList(),
                d.CreatedAtUtc, d.Version))
            .AsSplitQuery()
            .FirstOrDefaultAsync(ct);
}
