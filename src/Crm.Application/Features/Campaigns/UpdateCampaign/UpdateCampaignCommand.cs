using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Campaigns;

namespace Crm.Application.Features.Campaigns.UpdateCampaign;

public sealed record UpdateCampaignCommand(
    Guid Id,
    string Name,
    CampaignType Type,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal Budget,
    decimal ActualCost,
    decimal ExpectedRevenue,
    Guid OwnerId,
    string? Description) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Campaigns];
}
