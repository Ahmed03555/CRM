using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Users.Teams;

public sealed record GetTeamsQuery : IQuery<List<TeamDto>>;
