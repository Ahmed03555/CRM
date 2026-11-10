using System.Diagnostics;
using System.Text.Json;
using Crm.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Persistence.Outbox;

/// <summary>
/// Publishes pending outbox events to their MediatR handlers.
/// FOR UPDATE SKIP LOCKED lets several worker instances drain the outbox concurrently
/// without ever processing the same message twice.
/// </summary>
public sealed partial class ProcessOutboxJob(ApplicationDbContext db, IPublisher publisher, TimeProvider timeProvider, ILogger<ProcessOutboxJob> logger)
{
    private const int BatchSize = 100;
    private const int MaxAttempts = 5;
    private static readonly ActivitySource Source = new("Crm.Outbox");

    public Task RunAsync(CancellationToken cancellationToken) =>
        // Retrying execution strategy + explicit transaction must run as one retriable unit.
        db.Database.CreateExecutionStrategy().ExecuteAsync(ProcessBatchAsync, cancellationToken);

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var messages = await db.OutboxMessages
            .FromSqlRaw($"""
                SELECT * FROM outbox_messages
                WHERE processed_on_utc IS NULL AND attempts < {MaxAttempts}
                ORDER BY occurred_on_utc
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            ActivityContext.TryParse(message.TraceParent, null, out var parent);
            using var activity = Source.StartActivity("outbox.publish", ActivityKind.Consumer, parent);
            activity?.SetTag("outbox.type", message.Type);

            try
            {
                var type = Type.GetType(message.Type, throwOnError: true)!;
                var domainEvent = (IDomainEvent)JsonSerializer.Deserialize(message.Content, type)!;
                await publisher.Publish(domainEvent, cancellationToken);
                message.ProcessedOnUtc = timeProvider.GetUtcNow().UtcDateTime;
                message.Error = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.Attempts++;
                message.Error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                LogFailed(logger, ex, message.Id, message.Attempts);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {MessageId} failed (attempt {Attempt})")]
    private static partial void LogFailed(ILogger logger, Exception ex, Guid messageId, int attempt);
}
