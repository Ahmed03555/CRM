using Crm.Domain.Common;

namespace Crm.Domain.Users;

/// <summary>All user/auth related failures in one place (stable error codes for clients).</summary>
public static class UserErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Users.NotFound", $"User '{id}' was not found.");
    public static readonly Error EmailTaken = Error.Conflict("Users.EmailTaken", "Email is already in use.");
    public static readonly Error InvalidCredentials = Error.Unauthorized("Auth.InvalidCredentials", "Email or password is incorrect.");
    public static readonly Error LockedOut = Error.Forbidden("Auth.LockedOut", "Too many failed sign-in attempts. The account is locked for 15 minutes.");
    public static readonly Error Inactive = Error.Forbidden("Auth.Inactive", "This account is disabled.");
    public static readonly Error InvalidRefreshToken = Error.Unauthorized("Auth.InvalidRefreshToken", "Refresh token is invalid or expired.");
    public static readonly Error WrongPassword = Error.Validation("Users.WrongPassword", "Current password is incorrect.");
    public static readonly Error TeamNotFound = Error.NotFound("Teams.NotFound", "Team was not found.");
}
