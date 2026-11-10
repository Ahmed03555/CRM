using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Campaigns;

namespace Crm.Application.Features.Campaigns.CreateCampaign;

public sealed record CreateCampaignCommand(
    string Name,
    CampaignType Type,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal Budget,
    decimal ExpectedRevenue,
    Guid? OwnerId,
    string? Description) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Campaigns];
}
