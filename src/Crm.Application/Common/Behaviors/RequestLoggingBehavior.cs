using System.Diagnostics;
using Crm.Domain.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Common.Behaviors;

/// <summary>
/// Outermost pipeline step for every command/query:
///  * opens an OpenTelemetry span named after the request,
///  * records duration metrics,
///  * logs failures and flags SLOW requests (above the threshold) so they can be optimised.
/// </summary>
internal sealed class RequestLoggingBehavior<TRequest, TResponse>(
    ILogger<RequestLoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private static readonly string RequestName = typeof(TRequest).Name;
    private static readonly TimeSpan SlowThreshold = TimeSpan.FromMilliseconds(500);

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var activity = ApplicationDiagnostics.ActivitySource.StartActivity(RequestName);
        var start = Stopwatch.GetTimestamp();

        var response = await next();

        var elapsed = Stopwatch.GetElapsedTime(start);
        var tags = new TagList { { "request", RequestName }, { "success", response.IsSuccess } };
        ApplicationDiagnostics.RequestDuration.Record(elapsed.TotalMilliseconds, tags);

        if (response.IsFailure)
        {
            ApplicationDiagnostics.FailedRequests.Add(1, tags);
            activity?.SetStatus(ActivityStatusCode.Error, response.Error.Code);
            RequestLog.Failure(logger, RequestName, response.Error.Code, response.Error.Description);
        }

        if (elapsed > SlowThreshold)
        {
            ApplicationDiagnostics.SlowRequests.Add(1, tags);
            activity?.SetTag("crm.slow", true);
            RequestLog.Slow(logger, RequestName, elapsed.TotalMilliseconds);
        }

        return response;
    }
}

/// <summary>Source-generated log methods: zero allocations when the level is disabled.</summary>
internal static partial class RequestLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Request {Request} failed with {ErrorCode}: {ErrorDescription}")]
    public static partial void Failure(ILogger logger, string request, string errorCode, string errorDescription);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SLOW request {Request} took {ElapsedMs} ms")]
    public static partial void Slow(ILogger logger, string request, double elapsedMs);
}
