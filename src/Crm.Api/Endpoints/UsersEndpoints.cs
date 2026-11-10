using Crm.Api.Infrastructure;
using Crm.Application.Features.Users.CreateUser;
using Crm.Application.Features.Users.GetUsers;
using Crm.Application.Features.Users.Teams;
using Crm.Application.Features.Users.UnlockUser;
using Crm.Application.Features.Users.UpdateUser;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class UsersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/users").WithTags("Users");

        users.MapGet("/", async ([AsParameters] GetUsersQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        users.MapPost("/", async (CreateUserCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/users/{id}"))
            .RequireAuthorization(Policies.Admin);

        users.MapPut("/{id:guid}", async (Guid id, UpdateUserCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command with { Id = id }, ct)).ToHttp())
            .RequireAuthorization(Policies.Admin);

        users.MapPost("/{id:guid}/unlock", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UnlockUserCommand(id), ct)).ToHttp())
            .RequireAuthorization(Policies.Admin);

        var teams = app.MapGroup("/teams").WithTags("Teams");

        teams.MapGet("/", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetTeamsQuery(), ct)).ToHttp());

        teams.MapPost("/", async (CreateTeamCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/teams/{id}"))
            .RequireAuthorization(Policies.Admin);
    }
}
