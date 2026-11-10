using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.GetDealById;

public sealed record GetDealByIdQuery(Guid Id) : IQuery<DealDetailsDto>;
