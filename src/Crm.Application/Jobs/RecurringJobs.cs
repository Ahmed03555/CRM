using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Common.Notifications;
using Crm.Domain.Leads;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Jobs;

/// <summary>Nightly: re-scores every open lead in keyset-paginated batches (fresh DbContext per batch).</summary>
public sealed class RecalculateLeadScoresJob(IServiceScopeFactory scopeFactory, ICacheService cache, ILogger<RecalculateLeadScoresJob> logger)
{
    private const int BatchSize = 1_000;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Guid? lastId = null;
        var total = 0;

        while (true)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

            var batch = await db.Leads
                .Where(l => l.Status != LeadStatus.Converted)
                .Where(l => lastId == null || l.Id.CompareTo(lastId.Value) > 0)
                .OrderBy(l => l.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0) break;

            batch.ForEach(l => l.RecalculateScore());
            await db.SaveChangesAsync(cancellationToken);

            total += batch.Count;
            lastId = batch[^1].Id;
        }

        await cache.RemoveByTagsAsync([CacheTag.Leads], cancellationToken);
        logger.LogInformation("Re-scored {Count} leads", total);
    }
}

/// <summary>Every minute: reminds assignees about activities due in the next 15 minutes.</summary>
public sealed class ActivityReminderJob(IApplicationDbContext db, NotificationDispatcher notifier, TimeProvider timeProvider)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var horizon = now.AddMinutes(15);

        // Partial index on due_at WHERE completed_at IS NULL AND reminder_sent_at IS NULL.
        var due = await db.Activities
            .Where(a => a.CompletedAtUtc == null && a.ReminderSentAtUtc == null && a.DueAtUtc != null && a.DueAtUtc <= horizon)
            .OrderBy(a => a.DueAtUtc)
            .Take(500)
            .ToListAsync(cancellationToken);
        if (due.Count == 0) return;

        // One query for all assignee e-mails (no N+1).
        var assigneeIds = due.Select(a => a.AssignedToId).Distinct().ToList();
        var emails = await db.Users.Where(u => assigneeIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);

        foreach (var activity in due)
        {
            activity.MarkReminderSent(now);
            await notifier.NotifyAsync(activity.AssignedToId, "Reminder: " + activity.Subject,
                $"Due at {activity.DueAtUtc:HH:mm} UTC", "/activities", emails.GetValueOrDefault(activity.AssignedToId), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Every 5 minutes: alerts assignees (or the support managers) about tickets that breached their SLA.</summary>
public sealed class TicketSlaMonitorJob(IApplicationDbContext db, NotificationDispatcher notifier, TimeProvider timeProvider)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var breached = await db.Tickets
            .Where(t => t.ResolvedAtUtc == null && t.SlaDueAtUtc < now && t.SlaBreachNotifiedAtUtc == null)
            .Take(200)
            .ToListAsync(cancellationToken);
        if (breached.Count == 0) return;

        var managers = await db.Users
            .Where(u => u.IsActive && (u.Role == Domain.Users.UserRole.Manager || u.Role == Domain.Users.UserRole.Admin))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        foreach (var ticket in breached)
        {
            ticket.MarkSlaBreachNotified(now);
            IEnumerable<Guid> recipients = ticket.AssigneeId is { } assignee ? [assignee] : managers;
            foreach (var userId in recipients)
            {
                await notifier.NotifyAsync(userId, $"SLA breached: TCK-{ticket.Number}", ticket.Subject, $"/tickets/{ticket.Id}",
                    cancellationToken: cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Daily: deletes expired / revoked refresh tokens older than 30 days (keeps the table small).</summary>
public sealed class RefreshTokenCleanupJob(IApplicationDbContext db, TimeProvider timeProvider)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-30);

        // Set-based DELETE: one statement, no rows loaded into memory.
        await db.RefreshTokens
            .Where(t => t.ExpiresAtUtc < cutoff || (t.RevokedAtUtc != null && t.RevokedAtUtc < cutoff))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
