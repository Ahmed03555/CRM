using FluentValidation;

namespace Crm.Application.Features.Deals.CloseDeal;

internal sealed class LoseDealCommandValidator : AbstractValidator<LoseDealCommand>
{
    public LoseDealCommandValidator()
    {
        RuleFor(x => x.DealId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
