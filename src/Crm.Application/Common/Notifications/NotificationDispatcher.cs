using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Notifications;

namespace Crm.Application.Common.Notifications;

/// <summary>
/// One place that turns "tell user X something" into: a persisted in-app notification,
/// a real-time push to the open browser tab, and (optionally) a queued e-mail.
/// Every feature reuses it, so notification logic is never duplicated.
/// </summary>
public sealed class NotificationDispatcher(
    IApplicationDbContext db,
    IRealtimeNotifier realtime,
    IJobScheduler jobs,
    TimeProvider timeProvider)
{
    public async Task NotifyAsync(Guid userId, string title, string message, string? link,
        string? emailTo = null, CancellationToken cancellationToken = default)
    {
        var notification = Notification.Create(userId, title, message, link, timeProvider.GetUtcNow().UtcDateTime);
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(cancellationToken);

        await realtime.PushToUserAsync(userId, "notification",
            new { notification.Id, notification.Title, notification.Message, notification.Link, notification.CreatedAtUtc },
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(emailTo))
        {
            // E-mail is slow (SMTP round-trips) → always sent from the background worker.
            jobs.Enqueue<IEmailSender>(sender => sender.SendAsync(emailTo, title, $"<p>{System.Net.WebUtility.HtmlEncode(message)}</p>", CancellationToken.None));
        }
    }
}
