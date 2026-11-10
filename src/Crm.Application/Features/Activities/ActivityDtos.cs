using Crm.Domain.Activities;

namespace Crm.Application.Features.Activities;

public sealed record ActivityDto(
    Guid Id,
    ActivityType Type,
    string Subject,
    string? Description,
    DateTime? DueAtUtc,
    DateTime? CompletedAtUtc,
    ActivityPriority Priority,
    bool IsOverdue,
    Guid AssignedToId,
    string? AssignedToName,
    Guid? ContactId,
    Guid? CompanyId,
    Guid? DealId,
    Guid? LeadId,
    Guid? TicketId,
    DateTime CreatedAtUtc);
