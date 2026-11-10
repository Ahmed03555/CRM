using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Campaigns;

namespace Crm.Application.Features.Campaigns.GetCampaigns;

public sealed record GetCampaignsQuery(int Page = 1, int PageSize = Paging.DefaultPageSize, CampaignStatus? Status = null)
    : IQuery<PagedResult<CampaignDto>>;
