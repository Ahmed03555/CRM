using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Users.UnlockUser;

/// <summary>Admin: lifts a brute-force lockout before it expires.</summary>
public sealed record UnlockUserCommand(Guid UserId) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Users];
}
