using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler(IReadDbContext db, ICurrentUser currentUser, ICacheService cache)
    : IQueryHandler<GetCurrentUserQuery, UserDto>
{
    public async Task<Result<UserDto>> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;

        // "/me" is called on every page load by the front-end → cache it (evicted on user updates).
        var user = await cache.GetOrCreateAsync(
            $"users:{userId}",
            ct => db.Users.Where(u => u.Id == userId).Select(UserProjections.ToDto).FirstOrDefaultAsync(ct),
            TimeSpan.FromMinutes(5),
            [CacheTag.Users],
            cancellationToken);

        return user is null ? UserErrors.NotFound(userId) : user;
    }
}
