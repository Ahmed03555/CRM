using Crm.Domain.Common;
using FluentValidation;
using MediatR;

namespace Crm.Application.Common.Behaviors;

/// <summary>
/// Runs all FluentValidation validators for the request BEFORE the handler.
/// Invalid input never reaches the database, and the failure is returned as a
/// <see cref="ValidationError"/> Result (no exceptions on the hot path).
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private readonly IValidator<TRequest>[] _validators = validators as IValidator<TRequest>[] ?? validators.ToArray();

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (_validators.Length == 0)
        {
            return await next();
        }

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var errors = results
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .Select(f => Error.Validation(f.PropertyName, f.ErrorMessage))
            .Distinct()
            .ToArray();

        return errors.Length == 0
            ? await next()
            : ResultFactory<TResponse>.Failure(new ValidationError(errors));
    }
}
