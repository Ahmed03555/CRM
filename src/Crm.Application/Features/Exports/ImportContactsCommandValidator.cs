using FluentValidation;

namespace Crm.Application.Features.Exports;

internal sealed class ImportContactsCommandValidator : AbstractValidator<ImportContactsCommand>
{
    public ImportContactsCommandValidator() =>
        RuleFor(x => x.FileName).NotEmpty().Must(f => f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Only .csv files can be imported.");
}
