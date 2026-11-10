using FluentValidation;

namespace Crm.Application.Features.Activities.CreateActivity;

internal sealed class CreateActivityCommandValidator : AbstractValidator<CreateActivityCommand>
{
    public CreateActivityCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x)
            .Must(x => (x.ContactId ?? x.CompanyId ?? x.DealId ?? x.LeadId ?? x.TicketId) is not null)
            .WithName("RelatedTo")
            .WithMessage("An activity must be linked to a contact, company, deal, lead or ticket.");
    }
}
