using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Leads.ConvertLead;

internal sealed class ConvertLeadCommandValidator : AbstractValidator<ConvertLeadCommand>
{
    public ConvertLeadCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty();
        RuleFor(x => x.Currency).CurrencyCode();
        RuleFor(x => x.DealAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DealTitle).MaximumLength(200);
    }
}
