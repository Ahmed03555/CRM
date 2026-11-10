using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;

namespace Crm.Application.Features.Contacts.GetContacts;

public sealed record GetContactsQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    string? Search = null,
    Guid? CompanyId = null,
    Guid? OwnerId = null,
    string? Tag = null,
    string? SortBy = null,
    bool SortDescending = false) : IQuery<PagedResult<ContactListItemDto>>;
