using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Auth.Login;

/// <summary>Exchange email + password for an access token and a refresh token.</summary>
public sealed record LoginCommand(string Email, string Password) : ICommand<TokenResponse>;
