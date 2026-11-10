using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Contacts.GetContactById;

public sealed record GetContactByIdQuery(Guid Id) : IQuery<ContactDetailsDto>;
