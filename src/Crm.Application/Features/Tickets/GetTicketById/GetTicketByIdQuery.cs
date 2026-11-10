using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Tickets.GetTicketById;

public sealed record GetTicketByIdQuery(Guid Id) : IQuery<TicketDetailsDto>;
