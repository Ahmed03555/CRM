using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.Teams;

internal sealed class GetTeamsQueryHandler(IReadDbContext db, ICacheService cache) : IQueryHandler<GetTeamsQuery, List<TeamDto>>
{
    public async Task<Result<List<TeamDto>>> Handle(GetTeamsQuery request, CancellationToken cancellationToken)
    {
        // Small, rarely-changing reference data → cache for 30 minutes.
        // MemberCount is a correlated sub-query in the SAME SQL statement (no N+1).
        var teams = await cache.GetOrCreateAsync(
            "teams:all",
            ct => db.Teams
                .OrderBy(t => t.Name)
                .Select(t => new TeamDto(t.Id, t.Name, t.Description, t.ManagerId,
                    db.Users.Count(u => u.TeamId == t.Id && u.IsActive)))
                .ToListAsync(ct),
            TimeSpan.FromMinutes(30),
            [CacheTag.Teams],
            cancellationToken);

        return teams;
    }
}
