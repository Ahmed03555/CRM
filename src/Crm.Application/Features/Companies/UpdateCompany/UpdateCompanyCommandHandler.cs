using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Companies.UpdateCompany;

internal sealed class UpdateCompanyCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateCompanyCommand>
{
    public async Task<Result> Handle(UpdateCompanyCommand request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (company is null)
        {
            return CompanyErrors.NotFound(request.Id);
        }

        var domain = request.Domain?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(domain) &&
            await db.Companies.AnyAsync(c => c.Domain == domain && c.Id != request.Id, cancellationToken))
        {
            return CompanyErrors.DomainTaken;
        }

        company.Update(request.Name, domain, request.Industry, request.EmployeeCount, request.AnnualRevenue,
            request.Phone, request.Website, request.Address, request.OwnerId, request.Tags);

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
