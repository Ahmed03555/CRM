using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Auditing;

namespace Crm.Application.Features.Audit;

public sealed record AuditLogDto(
    Guid Id, string EntityName, Guid EntityId, AuditAction Action, string? Changes, Guid? UserId, string? UserName,
    string? TraceId, DateTime OccurredAtUtc);

/// <summary>Compliance view: who changed what. Keyset-paginated because the table grows forever.</summary>
public sealed record GetAuditLogsQuery(
    string? EntityName = null,
    Guid? EntityId = null,
    Guid? UserId = null,
    string? Cursor = null,
    int PageSize = 50) : IQuery<CursorPage<AuditLogDto>>;
