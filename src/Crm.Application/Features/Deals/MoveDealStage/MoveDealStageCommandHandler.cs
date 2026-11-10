using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.MoveDealStage;

internal sealed class MoveDealStageCommandHandler(IApplicationDbContext db, DealStageResolver stages, TimeProvider timeProvider)
    : ICommandHandler<MoveDealStageCommand>
{
    public async Task<Result> Handle(MoveDealStageCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.SingleOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null)
        {
            return DealErrors.NotFound(request.DealId);
        }

        var stage = await stages.GetStageAsync(request.StageId, cancellationToken);
        if (stage.IsFailure)
        {
            return stage;
        }

        var moved = deal.MoveToStage(stage.Value, timeProvider.GetUtcNow().UtcDateTime);
        if (moved.IsFailure)
        {
            return moved;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
