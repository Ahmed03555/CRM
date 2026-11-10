using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Campaigns;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Campaigns.UpdateCampaign;

internal sealed class UpdateCampaignCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateCampaignCommand>
{
    public async Task<Result> Handle(UpdateCampaignCommand request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (campaign is null)
        {
            return CampaignErrors.NotFound(request.Id);
        }

        var result = campaign.Update(request.Name, request.Type, request.StartDate, request.EndDate, request.Budget,
            request.ActualCost, request.ExpectedRevenue, request.OwnerId, request.Description);
        if (result.IsFailure)
        {
            return result;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
