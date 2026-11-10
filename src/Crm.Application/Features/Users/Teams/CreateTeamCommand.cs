using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Users.Teams;

public sealed record CreateTeamCommand(string Name, string? Description, Guid? ManagerId) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Teams];
}
