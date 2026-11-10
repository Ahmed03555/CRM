using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.UpdateUser;

internal sealed class UpdateUserCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateUserCommand>
{
    public async Task<Result> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(request.Id);
        }

        if (request.TeamId is { } teamId && !await db.Teams.AnyAsync(t => t.Id == teamId, cancellationToken))
        {
            return UserErrors.TeamNotFound;
        }

        user.Update(request.FullName, request.Role, request.TeamId, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
