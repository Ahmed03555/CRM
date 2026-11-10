using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Companies.DeleteCompany;

internal sealed class DeleteCompanyCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteCompanyCommand>
{
    public async Task<Result> Handle(DeleteCompanyCommand request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (company is null)
        {
            return CompanyErrors.NotFound(request.Id);
        }

        // Converted into an UPDATE ... SET is_deleted = true by the soft-delete interceptor.
        db.Companies.Remove(company);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
