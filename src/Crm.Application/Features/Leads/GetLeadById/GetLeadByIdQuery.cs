using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Leads.GetLeadById;

public sealed record GetLeadByIdQuery(Guid Id) : IQuery<LeadDetailsDto>;
