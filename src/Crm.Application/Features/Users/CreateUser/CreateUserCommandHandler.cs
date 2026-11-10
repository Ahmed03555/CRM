using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.CreateUser;

internal sealed class CreateUserCommandHandler(IApplicationDbContext db, IPasswordHasher passwordHasher)
    : ICommandHandler<CreateUserCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);

        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return UserErrors.EmailTaken;
        }

        if (request.TeamId is { } teamId && !await db.Teams.AnyAsync(t => t.Id == teamId, cancellationToken))
        {
            return UserErrors.TeamNotFound;
        }

        var user = User.Create(email, request.FullName, passwordHasher.Hash(request.Password), request.Role, request.TeamId);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return user.Id;
    }
}
