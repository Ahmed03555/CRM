using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Contacts.UpdateContact;

internal sealed class UpdateContactCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateContactCommand>
{
    public async Task<Result> Handle(UpdateContactCommand request, CancellationToken cancellationToken)
    {
        var contact = await db.Contacts.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (contact is null)
        {
            return ContactErrors.NotFound(request.Id);
        }

        var email = request.Email?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(email) &&
            await db.Contacts.AnyAsync(c => c.Email == email && c.Id != request.Id, cancellationToken))
        {
            return ContactErrors.EmailTaken;
        }

        if (request.CompanyId is { } companyId && !await db.Companies.AnyAsync(c => c.Id == companyId, cancellationToken))
        {
            return CompanyErrors.NotFound(companyId);
        }

        contact.Update(request.FirstName, request.LastName, email, request.Phone, request.JobTitle,
            request.CompanyId, request.OwnerId, request.Source, request.Tags);

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
