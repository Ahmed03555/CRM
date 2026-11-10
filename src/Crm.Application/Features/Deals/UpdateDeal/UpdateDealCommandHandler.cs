using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.UpdateDeal;

internal sealed class UpdateDealCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateDealCommand>
{
    public async Task<Result> Handle(UpdateDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await db.Deals.Include(d => d.LineItems).SingleOrDefaultAsync(d => d.Id == request.Id, cancellationToken);
        if (deal is null)
        {
            return DealErrors.NotFound(request.Id);
        }

        if (request.Version is { } version && version != deal.Version)
        {
            return CommonErrors.ConcurrencyConflict;
        }

        var references = await DealReferenceValidator.ValidateAsync(db, request.CompanyId, request.ContactId, cancellationToken);
        if (references.IsFailure)
        {
            return references;
        }

        deal.Update(request.Title, request.Amount, request.Currency, request.CompanyId, request.ContactId,
            request.OwnerId, request.ExpectedCloseDate, request.Tags);

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
