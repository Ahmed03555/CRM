using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Application.Common;
using Crm.Domain.Common;

namespace Crm.Application.Features.Activities.GetActivities;

internal sealed class GetActivitiesQueryHandler(IReadDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IQueryHandler<GetActivitiesQuery, CursorPage<ActivityDto>>
{
    public async Task<Result<CursorPage<ActivityDto>>> Handle(GetActivitiesQuery r, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var cursor = CursorPaging.Decode(r.Cursor);
        var userId = currentUser.UserId;

        var page = await db.Activities
            .WhereIf(cursor.HasValue, a => a.Id.CompareTo(cursor!.Value) < 0)
            .WhereIf(r.Mine, a => a.AssignedToId == userId)
            .WhereIf(r.Completed == true, a => a.CompletedAtUtc != null)
            .WhereIf(r.Completed == false, a => a.CompletedAtUtc == null)
            .WhereIf(r.OverdueOnly, a => a.CompletedAtUtc == null && a.DueAtUtc < now)
            .WhereIf(r.Type.HasValue, a => a.Type == r.Type)
            .WhereIf(r.ContactId.HasValue, a => a.ContactId == r.ContactId)
            .WhereIf(r.CompanyId.HasValue, a => a.CompanyId == r.CompanyId)
            .WhereIf(r.DealId.HasValue, a => a.DealId == r.DealId)
            .WhereIf(r.LeadId.HasValue, a => a.LeadId == r.LeadId)
            .WhereIf(r.TicketId.HasValue, a => a.TicketId == r.TicketId)
            .OrderByDescending(a => a.Id)
            .Select(a => new ActivityDto(
                a.Id, a.Type, a.Subject, a.Description, a.DueAtUtc, a.CompletedAtUtc, a.Priority,
                a.CompletedAtUtc == null && a.DueAtUtc < now,
                a.AssignedToId, db.Users.Where(u => u.Id == a.AssignedToId).Select(u => u.FullName).FirstOrDefault(),
                a.ContactId, a.CompanyId, a.DealId, a.LeadId, a.TicketId, a.CreatedAtUtc))
            .ToCursorPageAsync(r.PageSize, a => a.Id, cancellationToken);

        return page;
    }
}
