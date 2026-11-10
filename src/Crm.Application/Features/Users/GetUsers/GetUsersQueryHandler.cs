using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Users.GetUsers;

internal sealed class GetUsersQueryHandler(IReadDbContext db) : IQueryHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public async Task<Result<PagedResult<UserDto>>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var hasSearch = !string.IsNullOrWhiteSpace(request.Search);
        var pattern = hasSearch ? request.Search!.ToContainsPattern() : string.Empty;

        var page = await db.Users
            .WhereIf(hasSearch, u => EF.Functions.Like(u.FullName, pattern, Like.Escape) || EF.Functions.Like(u.Email, pattern, Like.Escape))
            .WhereIf(request.Role.HasValue, u => u.Role == request.Role)
            .WhereIf(request.TeamId.HasValue, u => u.TeamId == request.TeamId)
            .WhereIf(request.IsActive.HasValue, u => u.IsActive == request.IsActive)
            .OrderBy(u => u.FullName)
            .Select(UserProjections.ToDto)
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return page;
    }
}
