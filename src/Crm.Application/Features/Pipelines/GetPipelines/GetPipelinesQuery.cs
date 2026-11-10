using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Pipelines.GetPipelines;

public sealed record GetPipelinesQuery : IQuery<List<PipelineDto>>;
