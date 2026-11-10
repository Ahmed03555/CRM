using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Products.UpdateProduct;

internal sealed class UpdateProductCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateProductCommand>
{
    public async Task<Result> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound(request.Id);
        }

        var sku = request.Sku.Trim().ToUpperInvariant();
        if (await db.Products.AnyAsync(p => p.Sku == sku && p.Id != request.Id, cancellationToken))
        {
            return ProductErrors.SkuTaken;
        }

        product.Update(request.Name, sku, request.Description, request.UnitPrice, request.Currency, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
