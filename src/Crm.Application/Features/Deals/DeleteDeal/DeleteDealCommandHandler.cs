using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.DeleteDeal;

internal sealed class DeleteDealCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteDealCommand>
{
    public async Task<Result> Handle(DeleteDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.SingleOrDefaultAsync(d => d.Id == request.Id, cancellationToken);
        if (deal is null)
        {
            return DealErrors.NotFound(request.Id);
        }

        db.Deals.Remove(deal);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
