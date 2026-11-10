using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Deals;
using Crm.Domain.Pipelines;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals.GetDealBoard;

internal sealed class GetDealBoardQueryHandler(IReadDbContextFactory factory, ICacheService cache)
    : IQueryHandler<GetDealBoardQuery, DealBoardDto>
{
    public async Task<Result<DealBoardDto>> Handle(GetDealBoardQuery request, CancellationToken cancellationToken)
    {
        var board = await cache.GetOrCreateAsync(
            $"deals:board:{request}",
            ct => Load(request, ct),
            TimeSpan.FromSeconds(30),
            [CacheTag.Deals, CacheTag.Pipelines],
            cancellationToken);

        return board is null ? PipelineErrors.NoDefault : board;
    }

    private async Task<DealBoardDto?> Load(GetDealBoardQuery request, CancellationToken ct)
    {
        await using var db = factory.Create();

        var pipeline = await db.Pipelines
            .Where(p => request.PipelineId != null ? p.Id == request.PipelineId : p.IsDefault)
            .Select(p => new { p.Id, p.Name })
            .FirstOrDefaultAsync(ct);
        if (pipeline is null)
        {
            return null;
        }

        var take = Math.Clamp(request.CardsPerStage, 1, Paging.MaxPageSize);

        // The stage aggregates and the cards are INDEPENDENT queries → run them in parallel,
        // each on its own pooled context (a DbContext is not thread-safe).
        var totalsTask = LoadTotalsAsync(pipeline.Id, request.OwnerId, ct);
        var cardsTask = LoadCardsAsync(pipeline.Id, request.OwnerId, take, ct);
        await Task.WhenAll(totalsTask, cardsTask);

        var cardsByStage = cardsTask.Result.ToLookup(c => c.StageId);
        var columns = totalsTask.Result
            .Select(s => new DealBoardColumnDto(s.StageId, s.Name, s.Order, s.Probability, s.Count, s.Total,
                Math.Round(s.Total * s.Probability / 100m, 2),
                cardsByStage[s.StageId].Select(c => c.Card).ToList()))
            .ToList();

        return new DealBoardDto(pipeline.Id, pipeline.Name, columns);
    }

    private sealed record StageTotals(Guid StageId, string Name, int Order, int Probability, int Count, decimal Total);

    private sealed record StageCard(Guid StageId, DealCardDto Card);

    /// <summary>One GROUP BY query for every column header (count + sum).</summary>
    private async Task<List<StageTotals>> LoadTotalsAsync(Guid pipelineId, Guid? ownerId, CancellationToken ct)
    {
        await using var db = factory.Create();
        return await db.PipelineStages
            .Where(s => s.PipelineId == pipelineId)
            .OrderBy(s => s.Order)
            .Select(s => new StageTotals(s.Id, s.Name, s.Order, s.Probability,
                db.Deals.Count(d => d.StageId == s.Id && (ownerId == null || d.OwnerId == ownerId)),
                db.Deals.Where(d => d.StageId == s.Id && (ownerId == null || d.OwnerId == ownerId)).Sum(d => (decimal?)d.Amount) ?? 0))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Top-N cards per stage in ONE statement (PostgreSQL LATERAL join generated from
    /// SelectMany + Take) instead of one query per column (classic N+1).
    /// </summary>
    private async Task<List<StageCard>> LoadCardsAsync(Guid pipelineId, Guid? ownerId, int take, CancellationToken ct)
    {
        await using var db = factory.Create();
        return await db.PipelineStages
            .Where(s => s.PipelineId == pipelineId)
            .SelectMany(s => db.Deals
                .Where(d => d.StageId == s.Id && (ownerId == null || d.OwnerId == ownerId))
                .OrderByDescending(d => d.Amount)
                .Take(take)
                .Select(d => new StageCard(s.Id, new DealCardDto(d.Id, d.Title, d.Amount, d.Currency,
                    db.Companies.Where(c => c.Id == d.CompanyId).Select(c => c.Name).FirstOrDefault(),
                    d.OwnerId, d.ExpectedCloseDate))))
            .ToListAsync(ct);
    }
}
