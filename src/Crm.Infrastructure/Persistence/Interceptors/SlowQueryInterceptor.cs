using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Flags SQL statements slower than the threshold: logs the SQL and tags the current
/// OpenTelemetry span (db.slow = true) so slow queries are easy to find in Jaeger/Grafana.
/// </summary>
internal sealed partial class SlowQueryInterceptor(ILogger<SlowQueryInterceptor> logger) : DbCommandInterceptor
{
    private static readonly TimeSpan Threshold = TimeSpan.FromMilliseconds(200);

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        Check(command, eventData.Duration);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        Check(command, eventData.Duration);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result,
        CancellationToken cancellationToken = default)
    {
        Check(command, eventData.Duration);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void Check(DbCommand command, TimeSpan duration)
    {
        if (duration < Threshold) return;

        Activity.Current?.SetTag("db.slow", true);
        LogSlowQuery(logger, duration.TotalMilliseconds, command.CommandText);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SLOW SQL ({ElapsedMs} ms): {Sql}")]
    private static partial void LogSlowQuery(ILogger logger, double elapsedMs, string sql);
}
