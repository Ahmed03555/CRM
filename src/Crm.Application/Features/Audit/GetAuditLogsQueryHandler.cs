using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;

namespace Crm.Application.Features.Audit;

internal sealed class GetAuditLogsQueryHandler(IReadDbContext db) : IQueryHandler<GetAuditLogsQuery, CursorPage<AuditLogDto>>
{
    public async Task<Result<CursorPage<AuditLogDto>>> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var cursor = CursorPaging.Decode(request.Cursor);

        return await db.AuditLogs
            .WhereIf(!string.IsNullOrWhiteSpace(request.EntityName), a => a.EntityName == request.EntityName)
            .WhereIf(request.EntityId.HasValue, a => a.EntityId == request.EntityId)
            .WhereIf(request.UserId.HasValue, a => a.UserId == request.UserId)
            .WhereIf(cursor.HasValue, a => a.Id.CompareTo(cursor!.Value) < 0)
            .OrderByDescending(a => a.Id)
            .Select(a => new AuditLogDto(a.Id, a.EntityName, a.EntityId, a.Action, a.Changes, a.UserId,
                db.Users.Where(u => u.Id == a.UserId).Select(u => u.FullName).FirstOrDefault(),
                a.TraceId, a.OccurredAtUtc))
            .ToCursorPageAsync(request.PageSize, a => a.Id, cancellationToken);
    }
}
