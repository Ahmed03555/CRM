using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Users;

namespace Crm.Application.Features.Users.UpdateUser;

public sealed record UpdateUserCommand(Guid Id, string FullName, UserRole Role, Guid? TeamId, bool IsActive)
    : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Users, CacheTag.Teams];
}
