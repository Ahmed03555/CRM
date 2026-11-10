using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using MediatR;

namespace Crm.Application.Common.Behaviors;

/// <summary>
/// After a successful write, evicts every cached read model tagged as affected.
/// Handlers stay free of caching concerns — they only declare <see cref="ICacheInvalidator.CacheTags"/>.
/// </summary>
internal sealed class CacheInvalidationBehavior<TRequest, TResponse>(ICacheService cache)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICacheInvalidator
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next();

        if (response.IsSuccess)
        {
            await cache.RemoveByTagsAsync(request.CacheTags, cancellationToken);
        }

        return response;
    }
}
