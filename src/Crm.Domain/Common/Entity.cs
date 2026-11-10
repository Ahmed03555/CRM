using System.ComponentModel.DataAnnotations.Schema;

namespace Crm.Domain.Common;

/// <summary>
/// Base class for all entities.
/// Ids are time-ordered sequential GUIDs (see <see cref="SequentialGuid"/>): generated in-process
/// (no DB round-trip), appended at the end of the clustered index (no fragmentation) and usable
/// as keyset-pagination cursors.
/// </summary>
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected Entity() => Id = SequentialGuid.Create();

    public Guid Id { get; protected init; }

    [NotMapped]
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

/// <summary>
/// Entity with audit columns + soft delete + optimistic concurrency.
/// The audit fields are filled automatically by an EF Core interceptor.
/// </summary>
public abstract class AuditableEntity : Entity, ISoftDeletable
{
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedById { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? UpdatedById { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    /// <summary>SQL Server rowversion: changes on every UPDATE → optimistic concurrency token.</summary>
    public ulong Version { get; set; }
}

/// <summary>Marker for entities that are never physically deleted.</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
}
