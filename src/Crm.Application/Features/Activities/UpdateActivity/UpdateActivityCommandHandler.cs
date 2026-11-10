using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Activities;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Activities.UpdateActivity;

internal sealed class UpdateActivityCommandHandler(IApplicationDbContext db) : ICommandHandler<UpdateActivityCommand>
{
    public async Task<Result> Handle(UpdateActivityCommand request, CancellationToken cancellationToken)
    {
        var activity = await db.Activities.SingleOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (activity is null)
        {
            return ActivityErrors.NotFound(request.Id);
        }

        activity.Update(request.Type, request.Subject, request.Description, request.DueAtUtc, request.Priority, request.AssignedToId);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
