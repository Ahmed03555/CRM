using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Contacts;
using Crm.Domain.Tickets;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Tickets.CreateTicket;

internal sealed class CreateTicketCommandHandler(IApplicationDbContext db, TimeProvider timeProvider)
    : ICommandHandler<CreateTicketCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        if (request.ContactId is { } contactId && !await db.Contacts.AnyAsync(c => c.Id == contactId, cancellationToken))
        {
            return ContactErrors.NotFound(contactId);
        }

        if (request.AssigneeId is { } assigneeId && !await db.Users.AnyAsync(u => u.Id == assigneeId && u.IsActive, cancellationToken))
        {
            return UserErrors.NotFound(assigneeId);
        }

        // Company defaults to the contact's company (1 indexed lookup, only that column).
        var companyId = request.CompanyId ?? (request.ContactId is { } cid
            ? await db.Contacts.Where(c => c.Id == cid).Select(c => c.CompanyId).FirstOrDefaultAsync(cancellationToken)
            : null);

        var ticket = Ticket.Create(request.Subject, request.Description, request.Priority, request.ContactId, companyId,
            request.AssigneeId, timeProvider.GetUtcNow().UtcDateTime);

        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(cancellationToken);
        return ticket.Id;
    }
}
