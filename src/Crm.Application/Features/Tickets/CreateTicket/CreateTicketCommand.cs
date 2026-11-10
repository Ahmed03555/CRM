using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Tickets;

namespace Crm.Application.Features.Tickets.CreateTicket;

public sealed record CreateTicketCommand(
    string Subject,
    string? Description,
    TicketPriority Priority,
    Guid? ContactId,
    Guid? CompanyId,
    Guid? AssigneeId) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Tickets, CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard];
}
