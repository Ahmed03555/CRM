using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Crm.Domain.Pipelines;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.CloseDeal;

internal sealed class WinDealCommandHandler(IApplicationDbContext db, DealStageResolver stages, TimeProvider timeProvider)
    : ICommandHandler<WinDealCommand>
{
    public async Task<Result> Handle(WinDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.SingleOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null) return DealErrors.NotFound(request.DealId);

        var wonStage = await stages.GetStageOfTypeAsync(deal.PipelineId, StageType.Won, cancellationToken);
        if (wonStage.IsFailure) return wonStage;

        var result = deal.MarkWon(wonStage.Value, timeProvider.GetUtcNow().UtcDateTime);
        if (result.IsFailure) return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class LoseDealCommandHandler(IApplicationDbContext db, DealStageResolver stages, TimeProvider timeProvider)
    : ICommandHandler<LoseDealCommand>
{
    public async Task<Result> Handle(LoseDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.SingleOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null) return DealErrors.NotFound(request.DealId);

        var lostStage = await stages.GetStageOfTypeAsync(deal.PipelineId, StageType.Lost, cancellationToken);
        if (lostStage.IsFailure) return lostStage;

        var result = deal.MarkLost(lostStage.Value, request.Reason, timeProvider.GetUtcNow().UtcDateTime);
        if (result.IsFailure) return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
