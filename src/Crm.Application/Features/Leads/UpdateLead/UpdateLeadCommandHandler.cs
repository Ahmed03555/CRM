using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Leads.UpdateLead;

internal sealed class UpdateLeadCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateLeadCommand>
{
    public async Task<Result> Handle(UpdateLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await db.Leads.SingleOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lead is null)
        {
            return LeadErrors.NotFound(request.Id);
        }

        var result = lead.Update(request.FirstName, request.LastName, request.Email, request.Phone, request.CompanyName,
            request.JobTitle, request.Source, request.Status, request.OwnerId, request.Notes);
        if (result.IsFailure)
        {
            return result;
        }

        lead.AttributeToCampaign(request.CampaignId);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
