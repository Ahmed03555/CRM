using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Companies.GetCompanyById;

public sealed record GetCompanyByIdQuery(Guid Id) : IQuery<CompanyDetailsDto>;
