using System.Text.Json;
using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Crm.Application.Jobs;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Events;

/// <summary>Fans an event out to every matching webhook subscription (one queued job per subscriber).</summary>
public sealed class WebhookDispatcher(IReadDbContext db, ICacheService cache, IJobScheduler jobs, TimeProvider timeProvider)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Subscription(Guid Id, List<string> Events);

    public async Task DispatchAsync(string eventName, object data, CancellationToken cancellationToken)
    {
        // The active subscription list is read on EVERY event → cache it.
        var subscriptions = await cache.GetOrCreateAsync(
            "webhooks:active",
            ct => db.WebhookSubscriptions.Where(w => w.IsActive).Select(w => new Subscription(w.Id, w.Events)).ToListAsync(ct),
            TimeSpan.FromMinutes(10),
            [CacheTag.Webhooks],
            cancellationToken);

        var matching = subscriptions.Where(s => s.Events.Contains(Domain.Webhooks.WebhookSubscription.AllEvents) || s.Events.Contains(eventName)).ToList();
        if (matching.Count == 0) return;

        var payload = JsonSerializer.Serialize(new
        {
            id = Guid.CreateVersion7(),
            @event = eventName,
            occurredAt = timeProvider.GetUtcNow(),
            data
        }, Json);

        foreach (var subscription in matching)
        {
            var id = subscription.Id;
            jobs.Enqueue<DeliverWebhookJob>(job => job.RunAsync(id, eventName, payload, CancellationToken.None));
        }
    }
}
