using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.LineItems;

public sealed record AddDealLineItemCommand(Guid DealId, Guid ProductId, int Quantity, decimal? UnitPrice, decimal DiscountPercent)
    : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Dashboard];
}

public sealed record RemoveDealLineItemCommand(Guid DealId, Guid LineItemId) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Dashboard];
}
