using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Companies.GetCompanies;

internal sealed class GetCompaniesQueryValidator : AbstractValidator<GetCompaniesQuery>
{
    private static readonly string[] SortFields = ["name", "createdAt", "employees"];

    public GetCompaniesQueryValidator()
    {
        RuleFor(x => x.Page).ValidPage();
        RuleFor(x => x.PageSize).ValidPageSize();
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.SortBy)
            .Must(s => s is null || SortFields.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"SortBy must be one of: {string.Join(", ", SortFields)}.");
    }
}
