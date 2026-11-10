using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Users;

namespace Crm.Application.Features.Users.GetUsers;

public sealed record GetUsersQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    string? Search = null,
    UserRole? Role = null,
    Guid? TeamId = null,
    bool? IsActive = null) : IQuery<PagedResult<UserDto>>;
