using Crm.Api.Infrastructure;
using Crm.Application.Features.Companies.CreateCompany;
using Crm.Application.Features.Companies.DeleteCompany;
using Crm.Application.Features.Companies.GetCompanies;
using Crm.Application.Features.Companies.GetCompanyById;
using Crm.Application.Features.Companies.UpdateCompany;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class CompaniesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/companies").WithTags("Companies").RequireAuthorization(Policies.Sales);

        group.MapGet("/", async ([AsParameters] GetCompaniesQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCompanyByIdQuery(id), ct)).ToHttp());

        group.MapPost("/", async (CreateCompanyCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/companies/{id}"));

        group.MapPut("/{id:guid}", async (Guid id, UpdateCompanyCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { Id = id }, ct)).ToHttp());

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteCompanyCommand(id), ct)).ToHttp())
            .RequireAuthorization(Policies.Managers);
    }
}
