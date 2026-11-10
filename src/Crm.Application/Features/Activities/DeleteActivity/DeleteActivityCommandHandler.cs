using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Activities;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Activities.DeleteActivity;

internal sealed class DeleteActivityCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteActivityCommand>
{
    public async Task<Result> Handle(DeleteActivityCommand request, CancellationToken cancellationToken)
    {
        var activity = await db.Activities.SingleOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (activity is null)
        {
            return ActivityErrors.NotFound(request.Id);
        }

        db.Activities.Remove(activity);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
