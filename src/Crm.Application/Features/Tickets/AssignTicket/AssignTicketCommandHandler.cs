using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Tickets;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Tickets.AssignTicket;

internal sealed class AssignTicketCommandHandler(IApplicationDbContext db) : ICommandHandler<AssignTicketCommand>
{
    public async Task<Result> Handle(AssignTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.SingleOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken);
        if (ticket is null)
        {
            return TicketErrors.NotFound(request.TicketId);
        }

        if (!await db.Users.AnyAsync(u => u.Id == request.AssigneeId && u.IsActive, cancellationToken))
        {
            return UserErrors.NotFound(request.AssigneeId);
        }

        // Raises TicketAssignedEvent → assignee gets a real-time notification + e-mail (via outbox).
        ticket.Assign(request.AssigneeId);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
