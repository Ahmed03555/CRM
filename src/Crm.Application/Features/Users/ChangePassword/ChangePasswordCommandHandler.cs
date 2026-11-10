using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.ChangePassword;

internal sealed class ChangePasswordCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : ICommandHandler<ChangePasswordCommand>
{
    public async Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(currentUser.UserId);
        }

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            return UserErrors.WrongPassword;
        }

        user.ChangePassword(passwordHasher.Hash(request.NewPassword));

        // Security: sign out every other device.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
