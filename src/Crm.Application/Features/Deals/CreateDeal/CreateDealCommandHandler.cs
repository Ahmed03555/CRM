using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.CreateDeal;

internal sealed class CreateDealCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, DealStageResolver stages)
    : ICommandHandler<CreateDealCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateDealCommand request, CancellationToken cancellationToken)
    {
        var stage = await stages.ResolveInitialStageAsync(request.PipelineId, request.StageId, cancellationToken);
        if (stage.IsFailure)
        {
            return stage.Error;
        }

        var references = await DealReferenceValidator.ValidateAsync(db, request.CompanyId, request.ContactId, cancellationToken);
        if (references.IsFailure)
        {
            return references.Error;
        }

        var deal = Deal.Create(request.Title, request.Amount, request.Currency, stage.Value, request.CompanyId,
            request.ContactId, request.OwnerId ?? currentUser.UserId, request.ExpectedCloseDate, request.Tags);

        db.Deals.Add(deal);
        await db.SaveChangesAsync(cancellationToken);
        return deal.Id;
    }
}
