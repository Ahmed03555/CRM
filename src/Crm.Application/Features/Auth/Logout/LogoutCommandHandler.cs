using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Auth.Logout;

internal sealed class LogoutCommandHandler(
    IApplicationDbContext db,
    ITokenService tokenService,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var hash = tokenService.HashToken(request.RefreshToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Single UPDATE statement — no need to load the entity first.
        await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.UserId == currentUser.UserId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);

        return Result.Success();
    }
}
