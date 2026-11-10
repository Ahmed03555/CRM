using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Activities;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Activities.CompleteActivity;

internal sealed class CompleteActivityCommandHandler(IApplicationDbContext db, TimeProvider timeProvider)
    : ICommandHandler<CompleteActivityCommand>
{
    public async Task<Result> Handle(CompleteActivityCommand request, CancellationToken cancellationToken)
    {
        var activity = await db.Activities.SingleOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (activity is null)
        {
            return ActivityErrors.NotFound(request.Id);
        }

        if (request.Completed)
        {
            var result = activity.Complete(timeProvider.GetUtcNow().UtcDateTime);
            if (result.IsFailure) return result;
        }
        else
        {
            activity.Reopen();
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
