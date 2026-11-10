using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Campaigns;

namespace Crm.Application.Features.Campaigns.ChangeCampaignStatus;

public sealed record ChangeCampaignStatusCommand(Guid Id, CampaignStatus Status) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Campaigns];
}
