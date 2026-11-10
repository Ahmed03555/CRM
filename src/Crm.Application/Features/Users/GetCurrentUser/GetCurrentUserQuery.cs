using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Users.GetCurrentUser;

public sealed record GetCurrentUserQuery : IQuery<UserDto>;
