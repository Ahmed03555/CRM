namespace Crm.Infrastructure.Persistence.Outbox;

/// <summary>
/// Transactional outbox row. Domain events are written in the SAME transaction as the
/// business change, so an event can never be lost (crash) or published for a rolled-back change.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Type { get; init; }
    public required string Content { get; init; }
    public DateTime OccurredOnUtc { get; init; }
    public string? TraceParent { get; init; }
    public DateTime? ProcessedOnUtc { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
}
