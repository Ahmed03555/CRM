using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Products.CreateProduct;

internal sealed class CreateProductCommandHandler(IApplicationDbContext db) : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var sku = request.Sku.Trim().ToUpperInvariant();
        if (await db.Products.AnyAsync(p => p.Sku == sku, cancellationToken))
        {
            return ProductErrors.SkuTaken;
        }

        var product = Product.Create(request.Name, sku, request.Description, request.UnitPrice, request.Currency);
        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
        return product.Id;
    }
}
