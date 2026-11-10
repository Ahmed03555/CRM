using FluentValidation;

namespace Crm.Application.Features.Deals.LineItems;

internal sealed class AddDealLineItemCommandValidator : AbstractValidator<AddDealLineItemCommand>
{
    public AddDealLineItemCommandValidator()
    {
        RuleFor(x => x.DealId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100);
    }
}
