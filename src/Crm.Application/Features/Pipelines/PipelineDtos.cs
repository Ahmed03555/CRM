using Crm.Domain.Pipelines;

namespace Crm.Application.Features.Pipelines;

public sealed record PipelineStageDto(Guid Id, string Name, int Order, int Probability, StageType Type);

public sealed record PipelineDto(Guid Id, string Name, bool IsDefault, List<PipelineStageDto> Stages);
