using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Activities.GetActivities;

internal sealed class GetActivitiesQueryValidator : AbstractValidator<GetActivitiesQuery>
{
    public GetActivitiesQueryValidator()
    {
        RuleFor(x => x.PageSize).ValidPageSize();
        RuleFor(x => x.Cursor).Must(c => c is null || CursorPaging.Decode(c) is not null).WithMessage("Invalid cursor.");
    }
}
