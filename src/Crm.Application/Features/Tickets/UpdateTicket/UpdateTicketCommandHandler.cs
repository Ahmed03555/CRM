using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Tickets.UpdateTicket;

internal sealed class UpdateTicketCommandHandler(IApplicationDbContext db, TimeProvider timeProvider) : ICommandHandler<UpdateTicketCommand>
{
    public async Task<Result> Handle(UpdateTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.SingleOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (ticket is null)
        {
            return TicketErrors.NotFound(request.Id);
        }

        ticket.Update(request.Subject, request.Description, request.Priority, timeProvider.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
