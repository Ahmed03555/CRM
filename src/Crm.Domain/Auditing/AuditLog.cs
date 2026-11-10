using Crm.Domain.Common;

namespace Crm.Domain.Auditing;

public enum AuditAction
{
    Created = 1,
    Updated = 2,
    Deleted = 3
}

/// <summary>
/// Immutable "who changed what and when" record, written automatically for every
/// auditable entity in the same transaction as the change (compliance requirement).
/// </summary>
public sealed class AuditLog : Entity
{
    private AuditLog() { }

    public string EntityName { get; private set; } = null!;
    public Guid EntityId { get; private set; }
    public AuditAction Action { get; private set; }
    public string? Changes { get; private set; }
    public Guid? UserId { get; private set; }
    public string? TraceId { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static AuditLog Create(string entityName, Guid entityId, AuditAction action, string? changesJson,
        Guid? userId, string? traceId, DateTime nowUtc) => new()
    {
        EntityName = entityName,
        EntityId = entityId,
        Action = action,
        Changes = changesJson,
        UserId = userId,
        TraceId = traceId,
        OccurredAtUtc = nowUtc
    };
}
