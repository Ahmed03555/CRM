using Crm.Api.Infrastructure;
using Crm.Application.Features.Deals.CloseDeal;
using Crm.Application.Features.Deals.CreateDeal;
using Crm.Application.Features.Deals.DeleteDeal;
using Crm.Application.Features.Deals.GetDealBoard;
using Crm.Application.Features.Deals.GetDealById;
using Crm.Application.Features.Deals.GetDeals;
using Crm.Application.Features.Deals.LineItems;
using Crm.Application.Features.Deals.MoveDealStage;
using Crm.Application.Features.Deals.UpdateDeal;
using Crm.Application.Features.Pipelines.CreatePipeline;
using Crm.Application.Features.Pipelines.GetPipelines;
using Crm.Application.Features.Products.CreateProduct;
using Crm.Application.Features.Products.GetProducts;
using Crm.Application.Features.Products.UpdateProduct;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class DealsEndpoints : IEndpointGroup
{
    public sealed record MoveStageRequest(Guid StageId);

    public sealed record LoseRequest(string Reason);

    public void Map(IEndpointRouteBuilder app)
    {
        var deals = app.MapGroup("/deals").WithTags("Deals").RequireAuthorization(Policies.Sales);

        deals.MapGet("/", async ([AsParameters] GetDealsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        deals.MapGet("/board", async ([AsParameters] GetDealBoardQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        deals.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetDealByIdQuery(id), ct)).ToHttp());

        deals.MapPost("/", async (CreateDealCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/deals/{id}"));

        deals.MapPut("/{id:guid}", async (Guid id, UpdateDealCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { Id = id }, ct)).ToHttp());

        deals.MapPatch("/{id:guid}/stage", async (Guid id, MoveStageRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new MoveDealStageCommand(id, body.StageId), ct)).ToHttp());

        deals.MapPost("/{id:guid}/win", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new WinDealCommand(id), ct)).ToHttp());

        deals.MapPost("/{id:guid}/lose", async (Guid id, LoseRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new LoseDealCommand(id, body.Reason), ct)).ToHttp());

        deals.MapPost("/{id:guid}/line-items", async (Guid id, AddDealLineItemCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { DealId = id }, ct)).ToHttp());

        deals.MapDelete("/{id:guid}/line-items/{lineItemId:guid}", async (Guid id, Guid lineItemId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RemoveDealLineItemCommand(id, lineItemId), ct)).ToHttp());

        deals.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteDealCommand(id), ct)).ToHttp())
            .RequireAuthorization(Policies.Managers);
    }
}

internal sealed class PipelinesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/pipelines").WithTags("Pipelines");

        group.MapGet("/", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetPipelinesQuery(), ct)).ToHttp());

        group.MapPost("/", async (CreatePipelineCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/pipelines/{id}"))
            .RequireAuthorization(Policies.Admin);
    }
}

internal sealed class ProductsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/products").WithTags("Products");

        group.MapGet("/", async ([AsParameters] GetProductsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapPost("/", async (CreateProductCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/products/{id}"))
            .RequireAuthorization(Policies.Managers);

        group.MapPut("/{id:guid}", async (Guid id, UpdateProductCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command with { Id = id }, ct)).ToHttp())
            .RequireAuthorization(Policies.Managers);
    }
}
