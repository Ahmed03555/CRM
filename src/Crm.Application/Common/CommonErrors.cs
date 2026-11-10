using Crm.Domain.Common;

namespace Crm.Application.Common;

/// <summary>Errors that are not tied to a single aggregate.</summary>
public static class CommonErrors
{
    public static readonly Error ConcurrencyConflict = Error.Conflict(
        "Common.Concurrency", "The record was changed by someone else. Reload it and try again.");

    public static readonly Error Forbidden = Error.Forbidden(
        "Common.Forbidden", "You are not allowed to perform this action.");
}
