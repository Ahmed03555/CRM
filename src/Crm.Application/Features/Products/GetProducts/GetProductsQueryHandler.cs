using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Products.GetProducts;

/// <summary>The catalog changes rarely → long cache, evicted by product commands.</summary>
internal sealed class GetProductsQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    public async Task<Result<PagedResult<ProductDto>>> Handle(GetProductsQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"products:list:{request}",
            ct =>
            {
                var hasSearch = !string.IsNullOrWhiteSpace(request.Search);
                var pattern = hasSearch ? request.Search!.ToContainsPattern() : string.Empty;

                return db.Products
                    .WhereIf(request.ActiveOnly, p => p.IsActive)
                    .WhereIf(hasSearch, p => EF.Functions.Like(p.Name, pattern, Like.Escape) || EF.Functions.Like(p.Sku, pattern, Like.Escape))
                    .OrderBy(p => p.Name).ThenBy(p => p.Id)
                    .Select(p => new ProductDto(p.Id, p.Name, p.Sku, p.Description, p.UnitPrice, p.Currency, p.IsActive))
                    .ToPagedResultAsync(request.Page, request.PageSize, ct);
            },
            TimeSpan.FromMinutes(30),
            [CacheTag.Products],
            cancellationToken);
}
