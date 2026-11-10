using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Contacts.CreateContact;

internal sealed class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    public CreateContactCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.JobTitle).MaximumLength(150);
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Tags).ValidTags();
    }
}
