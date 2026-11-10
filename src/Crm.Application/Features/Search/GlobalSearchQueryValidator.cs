using FluentValidation;

namespace Crm.Application.Features.Search;

internal sealed class GlobalSearchQueryValidator : AbstractValidator<GlobalSearchQuery>
{
    public GlobalSearchQueryValidator()
    {
        // Trigram indexes need >= 2 characters to be selective.
        RuleFor(x => x.Term).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Limit).InclusiveBetween(1, 20);
    }
}
