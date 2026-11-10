using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Leads.GetLeadById;

internal sealed class GetLeadByIdQueryHandler(IReadDbContext db) : IQueryHandler<GetLeadByIdQuery, LeadDetailsDto>
{
    public async Task<Result<LeadDetailsDto>> Handle(GetLeadByIdQuery request, CancellationToken cancellationToken)
    {
        var lead = await db.Leads
            .Where(l => l.Id == request.Id)
            .Select(l => new LeadDetailsDto(
                l.Id, l.FirstName, l.LastName, l.Email, l.Phone, l.CompanyName, l.JobTitle, l.Source, l.Status,
                l.Score, l.OwnerId,
                db.Users.Where(u => u.Id == l.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                l.Notes, l.CampaignId,
                db.Campaigns.Where(c => c.Id == l.CampaignId).Select(c => c.Name).FirstOrDefault(),
                l.ConvertedContactId, l.ConvertedDealId, l.ConvertedAtUtc, l.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return lead is null ? LeadErrors.NotFound(request.Id) : lead;
    }
}
