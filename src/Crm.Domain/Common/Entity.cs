using System.ComponentModel.DataAnnotations.Schema;

namespace Crm.Domain.Common;

/// <summary>
/// Base class for all entities.
/// Ids are UUID v7 (time-ordered): they are generated in-process (no DB round-trip),
/// keep B-tree indexes compact (sequential inserts) and can be used as keyset-pagination cursors.
/// </summary>
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected Entity() => Id = Guid.CreateVersion7();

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

    /// <summary>Mapped to PostgreSQL's xmin system column for optimistic concurrency.</summary>
    public uint Version { get; set; }
}

/// <summary>Marker for entities that are never physically deleted.</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
}
