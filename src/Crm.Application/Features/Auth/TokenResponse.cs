using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Users;

namespace Crm.Application.Features.Auth;

public sealed record TokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);

/// <summary>Shared logic for login + refresh: issues a JWT and a rotated refresh token.</summary>
internal static class TokenIssuer
{
    public static TokenResponse Issue(IApplicationDbContext db, ITokenService tokens, User user, DateTime nowUtc,
        RefreshToken? replacing = null)
    {
        var accessToken = tokens.CreateAccessToken(user);
        var rawRefreshToken = tokens.GenerateRefreshToken();
        var refreshHash = tokens.HashToken(rawRefreshToken);

        var refreshToken = RefreshToken.Create(user.Id, refreshHash, nowUtc, tokens.RefreshTokenLifetime);
        db.RefreshTokens.Add(refreshToken);
        replacing?.Revoke(nowUtc, refreshHash);

        return new TokenResponse(accessToken.Token, accessToken.ExpiresAtUtc, rawRefreshToken, refreshToken.ExpiresAtUtc);
    }
}
