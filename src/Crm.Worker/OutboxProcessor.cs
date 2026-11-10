using Crm.Infrastructure.Persistence.Outbox;

namespace Crm.Worker;

/// <summary>
/// Drains the transactional outbox every second (much lower latency than a 1-minute cron).
/// Safe to run on many worker replicas thanks to UPDLOCK + READPAST row locking.
/// </summary>
internal sealed partial class OutboxProcessor(IServiceScopeFactory scopeFactory, ILogger<OutboxProcessor> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ProcessOutboxJob>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailure(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox processing failed")]
    private static partial void LogFailure(ILogger logger, Exception ex);
}
