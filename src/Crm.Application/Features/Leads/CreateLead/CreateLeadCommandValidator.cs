using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Leads.CreateLead;

internal sealed class CreateLeadCommandValidator : AbstractValidator<CreateLeadCommand>
{
    public CreateLeadCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.CompanyName).MaximumLength(200);
        RuleFor(x => x.JobTitle).MaximumLength(150);
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Email) || !string.IsNullOrWhiteSpace(x.Phone))
            .WithName("Contact").WithMessage("Either an email or a phone number is required.");
    }
}
