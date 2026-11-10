using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Companies.CreateCompany;

internal sealed class CreateCompanyCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateCompanyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCompanyCommand request, CancellationToken cancellationToken)
    {
        var domain = request.Domain?.Trim().ToLowerInvariant();

        // Duplicate prevention: unique (filtered) index on domain backs this check.
        if (!string.IsNullOrEmpty(domain) && await db.Companies.AnyAsync(c => c.Domain == domain, cancellationToken))
        {
            return CompanyErrors.DomainTaken;
        }

        var company = Company.Create(
            request.Name, domain, request.Industry, request.EmployeeCount, request.AnnualRevenue,
            request.Phone, request.Website, request.Address, request.OwnerId ?? currentUser.UserId, request.Tags);

        db.Companies.Add(company);
        await db.SaveChangesAsync(cancellationToken);

        return company.Id;
    }
}
