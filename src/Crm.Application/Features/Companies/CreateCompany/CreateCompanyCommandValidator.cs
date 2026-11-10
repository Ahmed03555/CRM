using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Companies.CreateCompany;

internal sealed class CreateCompanyCommandValidator : AbstractValidator<CreateCompanyCommand>
{
    public CreateCompanyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Domain).MaximumLength(255);
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.EmployeeCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AnnualRevenue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Website).MaximumLength(255);
        RuleFor(x => x.Tags).ValidTags();
    }
}
