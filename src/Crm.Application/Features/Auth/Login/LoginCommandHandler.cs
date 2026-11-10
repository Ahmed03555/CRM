using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Auth.Login;

internal sealed class LoginCommandHandler(
    IApplicationDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    TimeProvider timeProvider) : ICommandHandler<LoginCommand, TokenResponse>
{
    public async Task<Result<TokenResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);

        // Unique index on email → single index seek.
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Same error for "unknown email" and "wrong password" to avoid user enumeration.
        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return UserErrors.InvalidCredentials;
        }

        if (!user.IsActive)
        {
            return UserErrors.Inactive;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        user.RecordLogin(now);

        var response = TokenIssuer.Issue(db, tokenService, user, now);
        await db.SaveChangesAsync(cancellationToken);

        return response;
    }
}
