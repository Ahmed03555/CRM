using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Campaigns;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Campaigns.ChangeCampaignStatus;

internal sealed class ChangeCampaignStatusCommandHandler(IApplicationDbContext db) : ICommandHandler<ChangeCampaignStatusCommand>
{
    public async Task<Result> Handle(ChangeCampaignStatusCommand request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (campaign is null)
        {
            return CampaignErrors.NotFound(request.Id);
        }

        var result = campaign.ChangeStatus(request.Status);
        if (result.IsFailure)
        {
            return result;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
