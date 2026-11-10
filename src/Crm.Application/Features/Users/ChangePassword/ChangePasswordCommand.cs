using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Users.ChangePassword;

/// <summary>Signed-in user changes their own password. All their sessions are revoked.</summary>
public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand;
