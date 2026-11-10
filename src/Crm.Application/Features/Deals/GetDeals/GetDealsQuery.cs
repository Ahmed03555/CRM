using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Deals;

namespace Crm.Application.Features.Deals.GetDeals;

public sealed record GetDealsQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    string? Search = null,
    Guid? PipelineId = null,
    Guid? StageId = null,
    DealStatus? Status = null,
    Guid? OwnerId = null,
    Guid? CompanyId = null,
    Guid? ContactId = null,
    decimal? MinAmount = null,
    DateOnly? CloseDateFrom = null,
    DateOnly? CloseDateTo = null,
    string? SortBy = null,
    bool SortDescending = true) : IQuery<PagedResult<DealListItemDto>>;
