using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Leads;

namespace Crm.Application.Features.Leads.GetLeads;

public sealed record GetLeadsQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    string? Search = null,
    LeadStatus? Status = null,
    LeadSource? Source = null,
    Guid? OwnerId = null,
    Guid? CampaignId = null,
    int? MinScore = null,
    string? SortBy = null,
    bool SortDescending = true) : IQuery<PagedResult<LeadListItemDto>>;
