using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Tickets;

namespace Crm.Application.Features.Tickets.GetTickets;

public sealed record GetTicketsQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    string? Search = null,
    TicketStatus? Status = null,
    TicketPriority? Priority = null,
    Guid? AssigneeId = null,
    bool Unassigned = false,
    bool SlaBreachedOnly = false,
    Guid? ContactId = null,
    Guid? CompanyId = null) : IQuery<PagedResult<TicketListItemDto>>;
