using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Deals.CreateDeal;

internal sealed class CreateDealCommandValidator : AbstractValidator<CreateDealCommand>
{
    public CreateDealCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).CurrencyCode();
        RuleFor(x => x.Tags).ValidTags();
    }
}
