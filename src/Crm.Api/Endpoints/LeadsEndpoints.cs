using Crm.Api.Infrastructure;
using Crm.Application.Features.Leads.ConvertLead;
using Crm.Application.Features.Leads.CreateLead;
using Crm.Application.Features.Leads.DeleteLead;
using Crm.Application.Features.Leads.GetLeadById;
using Crm.Application.Features.Leads.GetLeads;
using Crm.Application.Features.Leads.UpdateLead;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class LeadsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/leads").WithTags("Leads").RequireAuthorization(Policies.Sales);

        group.MapGet("/", async ([AsParameters] GetLeadsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetLeadByIdQuery(id), ct)).ToHttp());

        group.MapPost("/", async (CreateLeadCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/leads/{id}"));

        group.MapPut("/{id:guid}", async (Guid id, UpdateLeadCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { Id = id }, ct)).ToHttp());

        group.MapPost("/{id:guid}/convert", async (Guid id, ConvertLeadCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { LeadId = id }, ct)).ToHttp());

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteLeadCommand(id), ct)).ToHttp());
    }
}
