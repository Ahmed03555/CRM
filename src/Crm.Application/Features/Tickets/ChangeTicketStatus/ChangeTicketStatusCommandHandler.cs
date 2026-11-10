using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Tickets.ChangeTicketStatus;

internal sealed class ChangeTicketStatusCommandHandler(IApplicationDbContext db, TimeProvider timeProvider)
    : ICommandHandler<ChangeTicketStatusCommand>
{
    public async Task<Result> Handle(ChangeTicketStatusCommand request, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.SingleOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken);
        if (ticket is null)
        {
            return TicketErrors.NotFound(request.TicketId);
        }

        var result = ticket.ChangeStatus(request.Status, timeProvider.GetUtcNow().UtcDateTime);
        if (result.IsFailure)
        {
            return result;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
