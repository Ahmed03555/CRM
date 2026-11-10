using Crm.Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;

namespace Crm.Infrastructure.Caching;

/// <summary>
/// ICacheService on top of .NET HybridCache:
///  * L1 = in-process memory (nanoseconds), L2 = Redis (shared by all app instances),
///  * stampede protection: concurrent misses for one key run the factory ONCE,
///  * tag-based invalidation (RemoveByTag) so a write evicts every dependent list/detail.
/// L1 is kept short so other instances behind the load balancer converge quickly after invalidation.
/// </summary>
internal sealed class HybridCacheService(HybridCache cache) : ICacheService
{
    private static readonly TimeSpan MaxLocalExpiration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiration = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        var ttl = expiration ?? DefaultExpiration;
        var options = new HybridCacheEntryOptions
        {
            Expiration = ttl,
            LocalCacheExpiration = ttl < MaxLocalExpiration ? ttl : MaxLocalExpiration
        };

        return await cache.GetOrCreateAsync(
            key,
            factory,
            static async (f, ct) => await f(ct),
            options,
            tags,
            cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(key, cancellationToken).AsTask();

    public Task RemoveByTagsAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default) =>
        cache.RemoveByTagAsync(tags, cancellationToken).AsTask();
}
