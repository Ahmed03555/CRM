using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.GetDealBoard;

/// <summary>Kanban board: per stage the totals + the first <paramref name="CardsPerStage"/> open deals.</summary>
public sealed record GetDealBoardQuery(Guid? PipelineId, Guid? OwnerId, int CardsPerStage = 25) : IQuery<DealBoardDto>;
