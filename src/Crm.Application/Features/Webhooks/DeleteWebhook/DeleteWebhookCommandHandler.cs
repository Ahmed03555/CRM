using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Webhooks.DeleteWebhook;

internal sealed class DeleteWebhookCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteWebhookCommand>
{
    public async Task<Result> Handle(DeleteWebhookCommand request, CancellationToken cancellationToken)
    {
        var webhook = await db.WebhookSubscriptions.SingleOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        if (webhook is null)
        {
            return WebhookErrors.NotFound(request.Id);
        }

        db.WebhookSubscriptions.Remove(webhook);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
