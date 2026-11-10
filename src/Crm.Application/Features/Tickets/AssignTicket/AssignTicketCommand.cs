using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Tickets.AssignTicket;

public sealed record AssignTicketCommand(Guid TicketId, Guid AssigneeId) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Tickets, CacheTag.Dashboard];
}
