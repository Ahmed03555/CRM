using FluentValidation;

namespace Crm.Application.Features.Campaigns.UpdateCampaign;

internal sealed class UpdateCampaignCommandValidator : AbstractValidator<UpdateCampaignCommand>
{
    public UpdateCampaignCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Budget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ActualCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ExpectedRevenue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Description).MaximumLength(4000);
    }
}
