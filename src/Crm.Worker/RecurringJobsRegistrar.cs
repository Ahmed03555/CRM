using Crm.Application.Jobs;
using Hangfire;

namespace Crm.Worker;

/// <summary>Registers (idempotently) every scheduled job at startup.</summary>
internal sealed class RecurringJobsRegistrar(IRecurringJobManager jobs) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var utc = new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc };

        jobs.AddOrUpdate<ActivityReminderJob>("activity-reminders", j => j.RunAsync(CancellationToken.None), Cron.Minutely(), utc);
        jobs.AddOrUpdate<TicketSlaMonitorJob>("ticket-sla-monitor", j => j.RunAsync(CancellationToken.None), "*/5 * * * *", utc);
        jobs.AddOrUpdate<RecalculateLeadScoresJob>("lead-scoring", j => j.RunAsync(CancellationToken.None), Cron.Daily(2), utc);
        jobs.AddOrUpdate<RefreshTokenCleanupJob>("refresh-token-cleanup", j => j.RunAsync(CancellationToken.None), Cron.Daily(3), utc);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
