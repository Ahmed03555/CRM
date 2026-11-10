using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Contacts;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Contacts.DeleteContact;

internal sealed class DeleteContactCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteContactCommand>
{
    public async Task<Result> Handle(DeleteContactCommand request, CancellationToken cancellationToken)
    {
        var contact = await db.Contacts.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (contact is null)
        {
            return ContactErrors.NotFound(request.Id);
        }

        db.Contacts.Remove(contact); // soft delete via interceptor
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
