using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Activities;

namespace Crm.Application.Features.Activities.UpdateActivity;

public sealed record UpdateActivityCommand(
    Guid Id,
    ActivityType Type,
    string Subject,
    string? Description,
    DateTime? DueAtUtc,
    ActivityPriority Priority,
    Guid AssignedToId) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Activities, CacheTag.Dashboard];
}
