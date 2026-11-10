using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.DeleteDeal;

public sealed record DeleteDealCommand(Guid Id) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Companies, CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard];
}
