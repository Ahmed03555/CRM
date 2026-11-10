using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Pipelines.GetPipelines;

internal sealed class GetPipelinesQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetPipelinesQuery, List<PipelineDto>>
{
    /// <summary>Reference data used by every deal screen → cached for an hour, evicted on change.</summary>
    public async Task<Result<List<PipelineDto>>> Handle(GetPipelinesQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            "pipelines:all",
            ct => db.Pipelines
                .OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name)
                .Select(p => new PipelineDto(p.Id, p.Name, p.IsDefault,
                    p.Stages.OrderBy(s => s.Order)
                        .Select(s => new PipelineStageDto(s.Id, s.Name, s.Order, s.Probability, s.Type))
                        .ToList()))
                .AsSplitQuery()
                .ToListAsync(ct),
            TimeSpan.FromHours(1),
            [CacheTag.Pipelines],
            cancellationToken);
}
