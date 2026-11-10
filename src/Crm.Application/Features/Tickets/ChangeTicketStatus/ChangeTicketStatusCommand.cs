using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Tickets;

namespace Crm.Application.Features.Tickets.ChangeTicketStatus;

public sealed record ChangeTicketStatusCommand(Guid TicketId, TicketStatus Status) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Tickets, CacheTag.Contacts, CacheTag.Dashboard];
}
