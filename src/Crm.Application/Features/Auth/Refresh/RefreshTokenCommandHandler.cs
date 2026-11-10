using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Auth.Refresh;

internal sealed class RefreshTokenCommandHandler(
    IApplicationDbContext db,
    ITokenService tokenService,
    TimeProvider timeProvider) : ICommandHandler<RefreshTokenCommand, TokenResponse>
{
    public async Task<Result<TokenResponse>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var hash = tokenService.HashToken(request.RefreshToken);

        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null)
        {
            return UserErrors.InvalidRefreshToken;
        }

        if (!token.IsActive(now))
        {
            // Reuse of an already-rotated token = likely theft → revoke the whole family.
            if (token.RevokedAtUtc is not null)
            {
                await db.RefreshTokens
                    .Where(t => t.UserId == token.UserId && t.RevokedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);
            }

            return UserErrors.InvalidRefreshToken;
        }

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == token.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return UserErrors.InvalidRefreshToken;
        }

        var response = TokenIssuer.Issue(db, tokenService, user, now, replacing: token);
        await db.SaveChangesAsync(cancellationToken);

        return response;
    }
}
