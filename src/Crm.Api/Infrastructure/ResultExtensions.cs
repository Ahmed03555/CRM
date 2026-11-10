using Crm.Domain.Common;

namespace Crm.Api.Infrastructure;

/// <summary>
/// THE single place where a Result becomes an HTTP response. Every endpoint uses it,
/// so status codes and the RFC 7807 problem format are identical across the whole API.
/// </summary>
public static class ResultExtensions
{
    public static IResult ToHttp(this Result result) =>
        result.IsSuccess ? Results.NoContent() : Problem(result.Error);

    public static IResult ToHttp<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> location) =>
        result.IsSuccess ? Results.Created(location(result.Value), new { id = result.Value }) : Problem(result.Error);

    public static IResult ToAccepted<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Accepted(value: new { jobId = result.Value }) : Problem(result.Error);

    private static IResult Problem(Error error)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status500InternalServerError
        };

        if (error is ValidationError validation)
        {
            var errors = validation.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

            return Results.ValidationProblem(errors, title: validation.Description,
                extensions: new Dictionary<string, object?> { ["code"] = validation.Code });
        }

        return Results.Problem(
            statusCode: status,
            title: error.Code,
            detail: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
