using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Deals.UpdateDeal;

internal sealed class UpdateDealCommandValidator : AbstractValidator<UpdateDealCommand>
{
    public UpdateDealCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).CurrencyCode();
        RuleFor(x => x.Tags).ValidTags();
    }
}
