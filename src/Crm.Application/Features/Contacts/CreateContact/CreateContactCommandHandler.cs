using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Contacts.CreateContact;

internal sealed class CreateContactCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateContactCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateContactCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim().ToLowerInvariant();

        // Duplicate detection (backed by a unique filtered index on email).
        if (!string.IsNullOrEmpty(email) && await db.Contacts.AnyAsync(c => c.Email == email, cancellationToken))
        {
            return ContactErrors.EmailTaken;
        }

        if (request.CompanyId is { } companyId && !await db.Companies.AnyAsync(c => c.Id == companyId, cancellationToken))
        {
            return CompanyErrors.NotFound(companyId);
        }

        var contact = Contact.Create(request.FirstName, request.LastName, email, request.Phone, request.JobTitle,
            request.CompanyId, request.OwnerId ?? currentUser.UserId, request.Source, request.Tags);

        db.Contacts.Add(contact);
        await db.SaveChangesAsync(cancellationToken);

        return contact.Id;
    }
}
