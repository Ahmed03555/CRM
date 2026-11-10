using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Pipelines;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Pipelines.CreatePipeline;

internal sealed class CreatePipelineCommandHandler(IApplicationDbContext db) : ICommandHandler<CreatePipelineCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreatePipelineCommand request, CancellationToken cancellationToken)
    {
        if (request.IsDefault)
        {
            // Only one default pipeline: un-flag the others with one UPDATE statement.
            await db.Pipelines.Where(p => p.IsDefault)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), cancellationToken);
        }

        var pipeline = Pipeline.Create(request.Name, request.IsDefault);
        foreach (var stage in request.Stages)
        {
            pipeline.AddStage(stage.Name, stage.Probability, stage.Type);
        }

        db.Pipelines.Add(pipeline);
        await db.SaveChangesAsync(cancellationToken);
        return pipeline.Id;
    }
}
