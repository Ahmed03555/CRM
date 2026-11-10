using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Campaigns;
using Crm.Domain.Common;

namespace Crm.Application.Features.Campaigns.CreateCampaign;

internal sealed class CreateCampaignCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateCampaignCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCampaignCommand request, CancellationToken cancellationToken)
    {
        var created = Campaign.Create(request.Name, request.Type, request.StartDate, request.EndDate, request.Budget,
            request.ExpectedRevenue, request.OwnerId ?? currentUser.UserId, request.Description);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Campaigns.Add(created.Value);
        await db.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
