using Crm.Domain.Common;
using MediatR;

namespace Crm.Application.Abstractions.Messaging;

/*
 * CQRS building blocks.
 *  - Commands change state and return Result / Result<T>.
 *  - Queries never change state and always return Result<T>.
 * Splitting them lets us optimise each side independently: commands use the
 * tracked write DbContext, queries use a no-tracking read DbContext (which can
 * point to a read replica) plus caching.
 */

/// <summary>Marker shared by all commands (used by pipeline behaviors).</summary>
public interface IBaseCommand;

public interface ICommand : IRequest<Result>, IBaseCommand;

public interface ICommand<TResponse> : IRequest<Result<TResponse>>, IBaseCommand;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;

/// <summary>
/// Implemented by commands that make cached data stale. After the command succeeds,
/// <c>CacheInvalidationBehavior</c> evicts every cache entry carrying these tags.
/// </summary>
public interface ICacheInvalidator
{
    IEnumerable<string> CacheTags { get; }
}
