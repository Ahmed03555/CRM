using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Activities;

namespace Crm.Application.Features.Activities.GetActivities;

/// <summary>
/// Timeline of a record (ContactId / DealId / ...) or "my agenda" (<paramref name="Mine"/> = true).
/// Uses cursor pagination → smooth infinite scroll on long timelines.
/// </summary>
public sealed record GetActivitiesQuery(
    string? Cursor = null,
    int PageSize = Paging.DefaultPageSize,
    bool Mine = false,
    bool? Completed = null,
    bool OverdueOnly = false,
    ActivityType? Type = null,
    Guid? ContactId = null,
    Guid? CompanyId = null,
    Guid? DealId = null,
    Guid? LeadId = null,
    Guid? TicketId = null) : IQuery<CursorPage<ActivityDto>>;
