using System.Linq.Expressions;
using Crm.Domain.Users;

namespace Crm.Application.Features.Users;

public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    Guid? TeamId,
    string? TeamName,
    bool IsActive,
    DateTime? LastLoginAtUtc);

public sealed record TeamDto(Guid Id, string Name, string? Description, Guid? ManagerId, int MemberCount);

internal static class UserProjections
{
    /// <summary>
    /// Reusable SQL projection: selects only the needed columns and joins Team
    /// in the same query (LEFT JOIN) — no N+1, no over-fetching (PasswordHash never leaves the DB).
    /// </summary>
    public static readonly Expression<Func<User, UserDto>> ToDto = u => new UserDto(
        u.Id, u.Email, u.FullName, u.Role, u.TeamId,
        u.Team != null ? u.Team.Name : null,
        u.IsActive, u.LastLoginAtUtc);
}
