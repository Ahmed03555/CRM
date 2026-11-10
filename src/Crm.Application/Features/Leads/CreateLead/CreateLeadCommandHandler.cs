using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Campaigns;
using Crm.Domain.Common;
using Crm.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Leads.CreateLead;

internal sealed class CreateLeadCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateLeadCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateLeadCommand request, CancellationToken cancellationToken)
    {
        if (request.CampaignId is { } campaignId && !await db.Campaigns.AnyAsync(c => c.Id == campaignId, cancellationToken))
        {
            return CampaignErrors.NotFound(campaignId);
        }

        var lead = Lead.Create(request.FirstName, request.LastName, request.Email, request.Phone, request.CompanyName,
            request.JobTitle, request.Source, request.OwnerId ?? currentUser.UserId, request.Notes);
        lead.AttributeToCampaign(request.CampaignId);

        db.Leads.Add(lead);
        await db.SaveChangesAsync(cancellationToken);
        return lead.Id;
    }
}
