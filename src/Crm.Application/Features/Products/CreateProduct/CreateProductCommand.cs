using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Products.CreateProduct;

public sealed record CreateProductCommand(string Name, string Sku, string? Description, decimal UnitPrice, string Currency)
    : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Products];
}
