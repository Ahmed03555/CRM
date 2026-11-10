using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Leads.CreateLead;

public sealed record CreateLeadCommand(
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? CompanyName,
    string? JobTitle,
    LeadSource Source,
    Guid? OwnerId,
    Guid? CampaignId,
    string? Notes) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Leads, CacheTag.Campaigns, CacheTag.Search, CacheTag.Dashboard];
}
