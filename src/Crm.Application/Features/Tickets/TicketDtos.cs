using Crm.Domain.Tickets;

namespace Crm.Application.Features.Tickets;

public sealed record TicketListItemDto(
    Guid Id,
    string Number,
    string Subject,
    TicketStatus Status,
    TicketPriority Priority,
    Guid? AssigneeId,
    string? AssigneeName,
    string? ContactName,
    DateTime SlaDueAtUtc,
    bool IsSlaBreached,
    DateTime CreatedAtUtc);

public sealed record TicketDetailsDto(
    Guid Id,
    string Number,
    string Subject,
    string? Description,
    TicketStatus Status,
    TicketPriority Priority,
    Guid? ContactId,
    string? ContactName,
    Guid? CompanyId,
    string? CompanyName,
    Guid? AssigneeId,
    string? AssigneeName,
    DateTime SlaDueAtUtc,
    bool IsSlaBreached,
    DateTime? FirstResponseAtUtc,
    DateTime? ResolvedAtUtc,
    DateTime CreatedAtUtc);
