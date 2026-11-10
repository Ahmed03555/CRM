using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Users;

namespace Crm.Application.Features.Users.CreateUser;

/// <summary>Admin creates an employee account.</summary>
public sealed record CreateUserCommand(string Email, string FullName, string Password, UserRole Role, Guid? TeamId)
    : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Users, CacheTag.Teams];
}
