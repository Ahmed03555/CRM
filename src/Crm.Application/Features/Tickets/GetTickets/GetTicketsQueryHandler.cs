using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Tickets.GetTickets;

/// <summary>
/// Not cached on purpose: the support queue must be real-time. Instead it relies on the
/// composite index (status, priority, sla_due_at) so the default "open queue" view is an index scan.
/// </summary>
internal sealed class GetTicketsQueryHandler(IReadDbContext db, TimeProvider timeProvider)
    : IQueryHandler<GetTicketsQuery, PagedResult<TicketListItemDto>>
{
    public async Task<Result<PagedResult<TicketListItemDto>>> Handle(GetTicketsQuery r, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var hasSearch = !string.IsNullOrWhiteSpace(r.Search);
        var pattern = hasSearch ? r.Search!.ToContainsPattern() : string.Empty;
        long? number = hasSearch && long.TryParse(r.Search!.Replace("TCK-", "", StringComparison.OrdinalIgnoreCase), out var n) ? n : null;

        var page = await db.Tickets
            .WhereIf(hasSearch, t => EF.Functions.Like(t.Subject, pattern, Like.Escape) || (number != null && t.Number == number))
            .WhereIf(r.Status.HasValue, t => t.Status == r.Status)
            .WhereIf(r.Priority.HasValue, t => t.Priority == r.Priority)
            .WhereIf(r.AssigneeId.HasValue, t => t.AssigneeId == r.AssigneeId)
            .WhereIf(r.Unassigned, t => t.AssigneeId == null)
            .WhereIf(r.SlaBreachedOnly, t => t.SlaDueAtUtc < now && t.ResolvedAtUtc == null)
            .WhereIf(r.ContactId.HasValue, t => t.ContactId == r.ContactId)
            .WhereIf(r.CompanyId.HasValue, t => t.CompanyId == r.CompanyId)
            // Most urgent first, then the closest SLA deadline.
            .OrderByDescending(t => t.Priority).ThenBy(t => t.SlaDueAtUtc).ThenBy(t => t.Id)
            .Select(t => new TicketListItemDto(
                t.Id, "TCK-" + t.Number, t.Subject, t.Status, t.Priority, t.AssigneeId,
                db.Users.Where(u => u.Id == t.AssigneeId).Select(u => u.FullName).FirstOrDefault(),
                db.Contacts.Where(c => c.Id == t.ContactId).Select(c => c.FirstName + " " + c.LastName).FirstOrDefault(),
                t.SlaDueAtUtc, t.ResolvedAtUtc == null && t.SlaDueAtUtc < now, t.CreatedAtUtc))
            .ToPagedResultAsync(r.Page, r.PageSize, cancellationToken);

        return page;
    }
}
