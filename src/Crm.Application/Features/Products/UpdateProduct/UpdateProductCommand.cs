using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Products.UpdateProduct;

public sealed record UpdateProductCommand(Guid Id, string Name, string Sku, string? Description, decimal UnitPrice, string Currency, bool IsActive)
    : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Products];
}
