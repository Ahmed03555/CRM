using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Jobs;

/// <summary>
/// Delivers ONE event to ONE subscriber. Throwing on failure lets the job queue retry
/// with exponential back-off, and one slow receiver can never delay another.
/// </summary>
public sealed class DeliverWebhookJob(IReadDbContext db, IWebhookSender sender)
{
    public async Task RunAsync(Guid subscriptionId, string eventName, string payloadJson, CancellationToken cancellationToken)
    {
        var target = await db.WebhookSubscriptions
            .Where(w => w.Id == subscriptionId && w.IsActive)
            .Select(w => new { w.Url, w.Secret })
            .FirstOrDefaultAsync(cancellationToken);

        if (target is null)
        {
            return; // unsubscribed meanwhile
        }

        await sender.SendAsync(target.Url, target.Secret, eventName, payloadJson, cancellationToken);
    }
}
