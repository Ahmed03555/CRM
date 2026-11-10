using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Auth.Logout;

/// <summary>Revokes a refresh token (log out of one device).</summary>
public sealed record LogoutCommand(string RefreshToken) : ICommand;
