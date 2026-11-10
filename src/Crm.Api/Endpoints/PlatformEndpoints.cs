using Crm.Api.Infrastructure;
using Crm.Application.Features.Attachments.DeleteAttachment;
using Crm.Application.Features.Attachments.GetAttachments;
using Crm.Application.Features.Attachments.UploadAttachment;
using Crm.Application.Features.Audit;
using Crm.Application.Features.Campaigns.ChangeCampaignStatus;
using Crm.Application.Features.Campaigns.CreateCampaign;
using Crm.Application.Features.Campaigns.GetCampaigns;
using Crm.Application.Features.Campaigns.UpdateCampaign;
using Crm.Application.Features.Dashboard;
using Crm.Application.Features.Notifications.GetNotifications;
using Crm.Application.Features.Notifications.MarkNotificationsRead;
using Crm.Application.Features.Search;
using Crm.Application.Features.Webhooks.CreateWebhook;
using Crm.Application.Features.Webhooks.DeleteWebhook;
using Crm.Application.Features.Webhooks.GetWebhooks;
using Crm.Domain.Campaigns;
using Crm.Domain.Common;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class SearchEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/search", async ([AsParameters] GlobalSearchQuery query, ISender sender, CancellationToken ct) =>
                (await sender.Send(query, ct)).ToHttp())
            .WithTags("Search");
}

internal sealed class DashboardEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/dashboard", async ([AsParameters] GetDashboardQuery query, ISender sender, CancellationToken ct) =>
                (await sender.Send(query, ct)).ToHttp())
            .WithTags("Dashboard");
}

internal sealed class CampaignsEndpoints : IEndpointGroup
{
    public sealed record StatusRequest(CampaignStatus Status);

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/campaigns").WithTags("Campaigns").RequireAuthorization(Policies.Sales);

        group.MapGet("/", async ([AsParameters] GetCampaignsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapPost("/", async (CreateCampaignCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/campaigns/{id}"))
            .RequireAuthorization(Policies.Managers);

        group.MapPut("/{id:guid}", async (Guid id, UpdateCampaignCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command with { Id = id }, ct)).ToHttp())
            .RequireAuthorization(Policies.Managers);

        group.MapPatch("/{id:guid}/status", async (Guid id, StatusRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ChangeCampaignStatusCommand(id, body.Status), ct)).ToHttp())
            .RequireAuthorization(Policies.Managers);
    }
}

internal sealed class AttachmentsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/attachments").WithTags("Attachments");

        group.MapGet("/", async ([AsParameters] GetAttachmentsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapPost("/", async (IFormFile file, RelatedEntityType entityType, Guid entityId, ISender sender, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                var command = new UploadAttachmentCommand(stream, file.FileName, file.ContentType, file.Length, entityType, entityId);
                return (await sender.Send(command, ct)).ToHttp();
            })
            .DisableAntiforgery(); // JWT (not cookies) → no CSRF risk; body size capped by Kestrel limits

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteAttachmentCommand(id), ct)).ToHttp());
    }
}

internal sealed class NotificationsEndpoints : IEndpointGroup
{
    public sealed record MarkReadRequest(IReadOnlyList<Guid>? Ids);

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/notifications").WithTags("Notifications");

        group.MapGet("/", async ([AsParameters] GetNotificationsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapPost("/read", async (MarkReadRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new MarkNotificationsReadCommand(body.Ids), ct)).ToHttp());
    }
}

internal sealed class AdminEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var webhooks = app.MapGroup("/webhooks").WithTags("Webhooks").RequireAuthorization(Policies.Admin);

        webhooks.MapGet("/", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetWebhooksQuery(), ct)).ToHttp());

        webhooks.MapPost("/", async (CreateWebhookCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToHttp());

        webhooks.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteWebhookCommand(id), ct)).ToHttp());

        app.MapGet("/audit-logs", async ([AsParameters] GetAuditLogsQuery query, ISender sender, CancellationToken ct) =>
                (await sender.Send(query, ct)).ToHttp())
            .WithTags("Audit")
            .RequireAuthorization(Policies.Managers);
    }
}
