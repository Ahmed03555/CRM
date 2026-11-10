using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;

namespace Crm.Application.Features.Companies.GetCompanies;

public sealed record GetCompaniesQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    string? Search = null,
    string? Industry = null,
    Guid? OwnerId = null,
    string? Tag = null,
    string? SortBy = null,
    bool SortDescending = false) : IQuery<PagedResult<CompanyListItemDto>>;
