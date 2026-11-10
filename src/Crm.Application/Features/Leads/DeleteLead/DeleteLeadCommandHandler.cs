using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Leads.DeleteLead;

internal sealed class DeleteLeadCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteLeadCommand>
{
    public async Task<Result> Handle(DeleteLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await db.Leads.SingleOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lead is null)
        {
            return LeadErrors.NotFound(request.Id);
        }

        db.Leads.Remove(lead);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
