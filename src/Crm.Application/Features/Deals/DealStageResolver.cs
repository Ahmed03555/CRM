using Crm.Application.Abstractions.Data;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Crm.Domain.Pipelines;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Deals;

/// <summary>
/// Stage look-ups shared by several deal commands (create / move / win / lose),
/// so the "which stage?" rules exist in exactly one place.
/// </summary>
public sealed class DealStageResolver(IApplicationDbContext db)
{
    public async Task<Result<PipelineStage>> ResolveInitialStageAsync(Guid? pipelineId, Guid? stageId, CancellationToken ct)
    {
        if (stageId is { } id)
        {
            var stage = await db.PipelineStages.SingleOrDefaultAsync(s => s.Id == id, ct);
            return stage is null ? PipelineErrors.StageNotFound : stage;
        }

        var first = await db.PipelineStages
            .Where(s => s.Type == StageType.Open)
            .Where(s => pipelineId != null
                ? s.PipelineId == pipelineId
                : db.Pipelines.Any(p => p.Id == s.PipelineId && p.IsDefault))
            .OrderBy(s => s.Order)
            .FirstOrDefaultAsync(ct);

        return first is null ? PipelineErrors.NoDefault : first;
    }

    public async Task<Result<PipelineStage>> GetStageAsync(Guid stageId, CancellationToken ct)
    {
        var stage = await db.PipelineStages.SingleOrDefaultAsync(s => s.Id == stageId, ct);
        return stage is null ? PipelineErrors.StageNotFound : stage;
    }

    public async Task<Result<PipelineStage>> GetStageOfTypeAsync(Guid pipelineId, StageType type, CancellationToken ct)
    {
        var stage = await db.PipelineStages.FirstOrDefaultAsync(s => s.PipelineId == pipelineId && s.Type == type, ct);
        return stage is null ? Domain.Deals.DealErrors.InvalidStageType : stage;
    }
}

internal static class DealReferenceValidator
{
    public static async Task<Result> ValidateAsync(IApplicationDbContext db, Guid? companyId, Guid? contactId, CancellationToken ct)
    {
        if (companyId is { } cid && !await db.Companies.AnyAsync(c => c.Id == cid, ct))
        {
            return CompanyErrors.NotFound(cid);
        }

        if (contactId is { } pid && !await db.Contacts.AnyAsync(c => c.Id == pid, ct))
        {
            return ContactErrors.NotFound(pid);
        }

        return Result.Success();
    }
}
