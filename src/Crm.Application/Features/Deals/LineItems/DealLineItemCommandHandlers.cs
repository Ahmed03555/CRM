using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Crm.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.LineItems;

internal sealed class AddDealLineItemCommandHandler(IApplicationDbContext db) : ICommandHandler<AddDealLineItemCommand, Guid>
{
    public async Task<Result<Guid>> Handle(AddDealLineItemCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.Include(d => d.LineItems).SingleOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null) return DealErrors.NotFound(request.DealId);

        // Only the 3 columns we need from the catalog.
        var product = await db.Products
            .Where(p => p.Id == request.ProductId)
            .Select(p => new { p.Name, p.UnitPrice, p.IsActive })
            .FirstOrDefaultAsync(cancellationToken);
        if (product is null) return ProductErrors.NotFound(request.ProductId);
        if (!product.IsActive) return DealErrors.ProductInactive;

        var result = deal.AddLineItem(request.ProductId, product.Name, request.Quantity,
            request.UnitPrice ?? product.UnitPrice, request.DiscountPercent);
        if (result.IsFailure) return result.Error;

        await db.SaveChangesAsync(cancellationToken);
        return deal.LineItems.Last().Id;
    }
}

internal sealed class RemoveDealLineItemCommandHandler(IApplicationDbContext db) : ICommandHandler<RemoveDealLineItemCommand>
{
    public async Task<Result> Handle(RemoveDealLineItemCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.Include(d => d.LineItems).SingleOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null) return DealErrors.NotFound(request.DealId);

        var result = deal.RemoveLineItem(request.LineItemId);
        if (result.IsFailure) return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
