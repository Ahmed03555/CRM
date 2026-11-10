using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Activities;

namespace Crm.Application.Features.Activities.CreateActivity;

public sealed record CreateActivityCommand(
    ActivityType Type,
    string Subject,
    string? Description,
    DateTime? DueAtUtc,
    ActivityPriority Priority,
    Guid? AssignedToId,
    Guid? ContactId,
    Guid? CompanyId,
    Guid? DealId,
    Guid? LeadId,
    Guid? TicketId) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Activities, CacheTag.Contacts, CacheTag.Dashboard];
}
