using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Activities;
using Crm.Domain.Common;

namespace Crm.Application.Features.Activities.CreateActivity;

internal sealed class CreateActivityCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateActivityCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateActivityCommand request, CancellationToken cancellationToken)
    {
        var activity = Activity.Create(request.Type, request.Subject, request.Description, request.DueAtUtc, request.Priority,
            request.AssignedToId ?? currentUser.UserId, request.ContactId, request.CompanyId, request.DealId,
            request.LeadId, request.TicketId);

        db.Activities.Add(activity);
        await db.SaveChangesAsync(cancellationToken);
        return activity.Id;
    }
}
