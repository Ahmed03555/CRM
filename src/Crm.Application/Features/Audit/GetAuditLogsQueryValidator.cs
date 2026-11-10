using Crm.Application.Common;
using FluentValidation;

namespace Crm.Application.Features.Audit;

internal sealed class GetAuditLogsQueryValidator : AbstractValidator<GetAuditLogsQuery>
{
    public GetAuditLogsQueryValidator()
    {
        RuleFor(x => x.PageSize).ValidPageSize();
        RuleFor(x => x.EntityName).MaximumLength(100);
        RuleFor(x => x.Cursor).Must(c => c is null || CursorPaging.Decode(c) is not null).WithMessage("Invalid cursor.");
    }
}
