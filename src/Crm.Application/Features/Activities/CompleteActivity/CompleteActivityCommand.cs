using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Activities.CompleteActivity;

/// <summary>Marks an activity done (or re-opens it when <paramref name="Completed"/> is false).</summary>
public sealed record CompleteActivityCommand(Guid Id, bool Completed = true) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Activities, CacheTag.Contacts, CacheTag.Dashboard];
}
