using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.MoveDealStage;

/// <summary>Kanban drag &amp; drop.</summary>
public sealed record MoveDealStageCommand(Guid DealId, Guid StageId) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Dashboard];
}
