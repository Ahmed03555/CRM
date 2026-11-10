using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Auth.Refresh;

/// <summary>Rotates a refresh token: the old one is revoked and a new pair is issued.</summary>
public sealed record RefreshTokenCommand(string RefreshToken) : ICommand<TokenResponse>;
