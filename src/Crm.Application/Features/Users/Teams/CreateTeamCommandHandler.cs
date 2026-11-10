using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.Teams;

internal sealed class CreateTeamCommandHandler(IApplicationDbContext db) : ICommandHandler<CreateTeamCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateTeamCommand request, CancellationToken cancellationToken)
    {
        if (request.ManagerId is { } managerId && !await db.Users.AnyAsync(u => u.Id == managerId, cancellationToken))
        {
            return UserErrors.NotFound(managerId);
        }

        var team = Team.Create(request.Name, request.Description, request.ManagerId);
        db.Teams.Add(team);
        await db.SaveChangesAsync(cancellationToken);

        return team.Id;
    }
}
