using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Tickets;

namespace Crm.Application.Features.Tickets.UpdateTicket;

public sealed record UpdateTicketCommand(Guid Id, string Subject, string? Description, TicketPriority Priority)
    : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Tickets, CacheTag.Search];
}
