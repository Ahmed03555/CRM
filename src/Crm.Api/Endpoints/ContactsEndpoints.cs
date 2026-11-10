using Crm.Api.Infrastructure;
using Crm.Application.Features.Contacts.CreateContact;
using Crm.Application.Features.Contacts.DeleteContact;
using Crm.Application.Features.Contacts.GetContactById;
using Crm.Application.Features.Contacts.GetContacts;
using Crm.Application.Features.Contacts.UpdateContact;
using Crm.Application.Features.Exports;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class ContactsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/contacts").WithTags("Contacts");

        group.MapGet("/", async ([AsParameters] GetContactsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetContactByIdQuery(id), ct)).ToHttp());

        group.MapPost("/", async (CreateContactCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/v1/contacts/{id}"));

        group.MapPut("/{id:guid}", async (Guid id, UpdateContactCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command with { Id = id }, ct)).ToHttp());

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteContactCommand(id), ct)).ToHttp())
            .RequireAuthorization(Policies.Managers);

        // Long-running → 202 Accepted + job id; the user is notified when the file is ready.
        group.MapPost("/export", async (ExportContactsCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToAccepted());

        group.MapPost("/import", async (IFormFile file, ISender sender, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return (await sender.Send(new ImportContactsCommand(stream, file.FileName), ct)).ToAccepted();
            })
            .DisableAntiforgery()
            .RequireAuthorization(Policies.Managers);
    }
}
