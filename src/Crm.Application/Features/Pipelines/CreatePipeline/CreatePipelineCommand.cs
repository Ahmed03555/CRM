using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Pipelines;

namespace Crm.Application.Features.Pipelines.CreatePipeline;

public sealed record CreatePipelineStage(string Name, int Probability, StageType Type);

public sealed record CreatePipelineCommand(string Name, bool IsDefault, IReadOnlyList<CreatePipelineStage> Stages)
    : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Pipelines];
}
