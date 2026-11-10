using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Leads;

namespace Crm.Application.Features.Leads.UpdateLead;

public sealed record UpdateLeadCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? CompanyName,
    string? JobTitle,
    LeadSource Source,
    LeadStatus Status,
    Guid OwnerId,
    Guid? CampaignId,
    string? Notes) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Leads, CacheTag.Campaigns, CacheTag.Search, CacheTag.Dashboard];
}
