using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Activities.DeleteActivity;

public sealed record DeleteActivityCommand(Guid Id) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Activities, CacheTag.Contacts, CacheTag.Dashboard];
}
