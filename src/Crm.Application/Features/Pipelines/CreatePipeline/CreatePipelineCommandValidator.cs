using Crm.Domain.Pipelines;
using FluentValidation;

namespace Crm.Application.Features.Pipelines.CreatePipeline;

internal sealed class CreatePipelineCommandValidator : AbstractValidator<CreatePipelineCommand>
{
    public CreatePipelineCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Stages).NotEmpty().Must(s => s.Count <= 20).WithMessage("A pipeline can have at most 20 stages.");
        RuleFor(x => x.Stages)
            .Must(s => s.Any(st => st.Type == StageType.Won) && s.Any(st => st.Type == StageType.Lost))
            .WithMessage("A pipeline needs exactly one Won and one Lost stage.")
            .Must(s => s.Count(st => st.Type == StageType.Won) == 1 && s.Count(st => st.Type == StageType.Lost) == 1)
            .WithMessage("A pipeline needs exactly one Won and one Lost stage.");
        RuleForEach(x => x.Stages).ChildRules(stage =>
        {
            stage.RuleFor(s => s.Name).NotEmpty().MaximumLength(100);
            stage.RuleFor(s => s.Probability).InclusiveBetween(0, 100);
            stage.RuleFor(s => s.Type).IsInEnum();
        });
    }
}
