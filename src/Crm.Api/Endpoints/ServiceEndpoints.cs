using Crm.Api.Infrastructure;
using Crm.Application.Features.Activities.CompleteActivity;
using Crm.Application.Features.Activities.CreateActivity;
using Crm.Application.Features.Activities.DeleteActivity;
using Crm.Application.Features.Activities.GetActivities;
using Crm.Application.Features.Activities.UpdateActivity;
using Crm.Application.Features.Tickets.AssignTicket;
using Crm.Application.Features.Tickets.ChangeTicketStatus;
using Crm.Application.Features.Tickets.CreateTicket;
using Crm.Application.Features.Tickets.GetTicketById;
using Crm.Application.Features.Tickets.GetTickets;
using Crm.Application.Features.Tickets.UpdateTicket;
using Crm.Domain.Tickets;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class ActivitiesEndpoints : IEndpointGroup
{
    public sealed record CompleteRequest(bool Completed = true);

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/activities").WithTags("Activities");

        group.MapGet("/", async ([AsParameters] GetActivitiesQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapPost("/", async (CreateActivityCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/activities/{id}"));

        group.MapPut("/{id:guid}", async (Guid id, UpdateActivityCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { Id = id }, ct)).ToHttp());

        group.MapPost("/{id:guid}/complete", async (Guid id, CompleteRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CompleteActivityCommand(id, body.Completed), ct)).ToHttp());

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteActivityCommand(id), ct)).ToHttp());
    }
}

internal sealed class TicketsEndpoints : IEndpointGroup
{
    public sealed record AssignRequest(Guid AssigneeId);

    public sealed record StatusRequest(TicketStatus Status);

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/tickets").WithTags("Tickets").RequireAuthorization(Policies.Support);

        group.MapGet("/", async ([AsParameters] GetTicketsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetTicketByIdQuery(id), ct)).ToHttp());

        group.MapPost("/", async (CreateTicketCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/tickets/{id}"));

        group.MapPut("/{id:guid}", async (Guid id, UpdateTicketCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { Id = id }, ct)).ToHttp());

        group.MapPatch("/{id:guid}/assignee", async (Guid id, AssignRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new AssignTicketCommand(id, body.AssigneeId), ct)).ToHttp());

        group.MapPatch("/{id:guid}/status", async (Guid id, StatusRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ChangeTicketStatusCommand(id, body.Status), ct)).ToHttp());
    }
}
