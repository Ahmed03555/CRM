using Crm.Domain.Common;

namespace Crm.Domain.Pipelines;

public enum StageType
{
    Open = 1,
    Won = 2,
    Lost = 3
}

/// <summary>A sales process (e.g. "New business", "Renewals") made of ordered stages.</summary>
public sealed class Pipeline : AuditableEntity
{
    private readonly List<PipelineStage> _stages = [];

    private Pipeline() { }

    public string Name { get; private set; } = null!;
    public bool IsDefault { get; private set; }
    public IReadOnlyCollection<PipelineStage> Stages => _stages.AsReadOnly();

    public static Pipeline Create(string name, bool isDefault) => new() { Name = name.Trim(), IsDefault = isDefault };

    public PipelineStage AddStage(string name, int probability, StageType type)
    {
        var stage = PipelineStage.Create(Id, name, _stages.Count + 1, probability, type);
        _stages.Add(stage);
        return stage;
    }

    public void SetDefault(bool isDefault) => IsDefault = isDefault;

    public void Rename(string name) => Name = name.Trim();
}

/// <summary>A step in a pipeline with a win probability used for revenue forecasting.</summary>
public sealed class PipelineStage : Entity
{
    private PipelineStage() { }

    public Guid PipelineId { get; private set; }
    public string Name { get; private set; } = null!;
    public int Order { get; private set; }
    public int Probability { get; private set; }
    public StageType Type { get; private set; }

    internal static PipelineStage Create(Guid pipelineId, string name, int order, int probability, StageType type) => new()
    {
        PipelineId = pipelineId,
        Name = name.Trim(),
        Order = order,
        Probability = type switch
        {
            StageType.Won => 100,
            StageType.Lost => 0,
            _ => Math.Clamp(probability, 0, 100)
        },
        Type = type
    };
}

public static class PipelineErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Pipelines.NotFound", $"Pipeline '{id}' was not found.");
    public static readonly Error StageNotFound = Error.NotFound("Pipelines.StageNotFound", "Stage was not found in this pipeline.");
    public static readonly Error NoDefault = Error.NotFound("Pipelines.NoDefault", "No default pipeline is configured.");
}
