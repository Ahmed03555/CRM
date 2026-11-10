using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.CloseDeal;

public sealed record LoseDealCommand(Guid DealId, string Reason) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Companies, CacheTag.Dashboard];
}
