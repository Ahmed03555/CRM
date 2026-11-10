using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Tickets.GetTicketById;

internal sealed class GetTicketByIdQueryHandler(IReadDbContext db, TimeProvider timeProvider)
    : IQueryHandler<GetTicketByIdQuery, TicketDetailsDto>
{
    public async Task<Result<TicketDetailsDto>> Handle(GetTicketByIdQuery request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var ticket = await db.Tickets
            .Where(t => t.Id == request.Id)
            .Select(t => new TicketDetailsDto(
                t.Id, "TCK-" + t.Number, t.Subject, t.Description, t.Status, t.Priority,
                t.ContactId, db.Contacts.Where(c => c.Id == t.ContactId).Select(c => c.FirstName + " " + c.LastName).FirstOrDefault(),
                t.CompanyId, db.Companies.Where(c => c.Id == t.CompanyId).Select(c => c.Name).FirstOrDefault(),
                t.AssigneeId, db.Users.Where(u => u.Id == t.AssigneeId).Select(u => u.FullName).FirstOrDefault(),
                t.SlaDueAtUtc, t.ResolvedAtUtc == null && t.SlaDueAtUtc < now,
                t.FirstResponseAtUtc, t.ResolvedAtUtc, t.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return ticket is null ? TicketErrors.NotFound(request.Id) : ticket;
    }
}
