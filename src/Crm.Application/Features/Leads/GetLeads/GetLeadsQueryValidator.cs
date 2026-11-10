using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Leads.GetLeads;

internal sealed class GetLeadsQueryValidator : AbstractValidator<GetLeadsQuery>
{
    private static readonly string[] SortFields = ["score", "createdAt", "name"];

    public GetLeadsQueryValidator()
    {
        RuleFor(x => x.Page).ValidPage();
        RuleFor(x => x.PageSize).ValidPageSize();
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.MinScore).InclusiveBetween(0, 100);
        RuleFor(x => x.SortBy)
            .Must(s => s is null || SortFields.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"SortBy must be one of: {string.Join(", ", SortFields)}.");
    }
}
