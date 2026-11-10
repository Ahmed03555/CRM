namespace Crm.Domain.Common;

/// <summary>
/// Category of a failure. The API layer maps each type to an HTTP status code,
/// so business code never has to know about HTTP.
/// </summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5
}

/// <summary>
/// An expected, recoverable failure (part of the Result pattern).
/// Exceptions are reserved for truly exceptional situations.
/// </summary>
public record Error(string Code, string Description, ErrorType Type)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);
    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);
    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);
    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);
}

/// <summary>Aggregates several field-level validation errors into one failure.</summary>
public sealed record ValidationError(Error[] Errors)
    : Error("Validation.General", "One or more validation errors occurred.", ErrorType.Validation);
