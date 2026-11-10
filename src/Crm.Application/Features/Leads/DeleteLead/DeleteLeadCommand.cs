using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Leads.DeleteLead;

public sealed record DeleteLeadCommand(Guid Id) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Leads, CacheTag.Campaigns, CacheTag.Search, CacheTag.Dashboard];
}
