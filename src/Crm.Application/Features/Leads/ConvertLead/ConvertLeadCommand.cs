using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Leads.ConvertLead;

/// <summary>
/// Qualifies a lead: creates a Contact, re-uses or creates the Company and optionally
/// opens a Deal in the default pipeline — all in ONE transaction.
/// </summary>
public sealed record ConvertLeadCommand(
    Guid LeadId,
    bool CreateCompany,
    bool CreateDeal,
    string? DealTitle,
    decimal? DealAmount,
    string Currency = "USD") : ICommand<ConvertLeadResult>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags =>
        [CacheTag.Leads, CacheTag.Contacts, CacheTag.Companies, CacheTag.Deals, CacheTag.Search, CacheTag.Dashboard, CacheTag.Campaigns];
}
