using Crm.Application.Common;
using Crm.Application.Common.Behaviors;
using Crm.Application.Features.Companies.CreateCompany;
using Crm.Application.Jobs;
using Crm.Domain.Common;
using Crm.Infrastructure.Persistence;
using FluentValidation;

namespace Crm.UnitTests.Application;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task Invalid_request_short_circuits_with_validation_error()
    {
        IValidator<CreateCompanyCommand>[] validators = [new CreateCompanyCommandValidator()];
        var behavior = new ValidationBehavior<CreateCompanyCommand, Result<Guid>>(validators);
        var command = new CreateCompanyCommand("", null, null, -1, null, null, null, null, null, null);
        var handlerCalled = false;

        var result = await behavior.Handle(command, _ =>
        {
            handlerCalled = true;
            return Task.FromResult(Result.Success(Guid.NewGuid()));
        }, CancellationToken.None);

        handlerCalled.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>().Errors.Length.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Valid_request_reaches_the_handler()
    {
        IValidator<CreateCompanyCommand>[] validators = [new CreateCompanyCommandValidator()];
        var behavior = new ValidationBehavior<CreateCompanyCommand, Result<Guid>>(validators);
        var command = new CreateCompanyCommand("Acme", "acme.com", null, 10, null, null, null, null, null, ["b2b"]);
        var id = Guid.NewGuid();

        var result = await behavior.Handle(command, _ => Task.FromResult(Result.Success(id)), CancellationToken.None);

        result.Value.ShouldBe(id);
    }
}

public sealed class PagingTests
{
    [Theory]
    [InlineData(0, 0, 1, Paging.DefaultPageSize)]
    [InlineData(-5, 1000, 1, Paging.MaxPageSize)]
    [InlineData(3, 10, 3, 10)]
    public void Normalize_clamps_values(int page, int size, int expectedPage, int expectedSize) =>
        Paging.Normalize(page, size).ShouldBe((expectedPage, expectedSize));

    [Fact]
    public void Cursor_round_trips()
    {
        var id = Guid.CreateVersion7();
        CursorPaging.Decode(CursorPaging.Encode(id)).ShouldBe(id);
        CursorPaging.Decode("garbage").ShouldBeNull();
    }

    [Fact]
    public void Search_pattern_escapes_like_wildcards() =>
        "50%_off\\".ToContainsPattern().ShouldBe("%50\\%\\_off\\\\%");
}

public sealed class CsvTests
{
    [Fact]
    public void Parse_handles_quotes_and_commas() =>
        Csv.Parse("\"Doe, John\",\"He said \"\"hi\"\"\",plain").ShouldBe(["Doe, John", "He said \"hi\"", "plain"]);

    [Fact]
    public void Line_escapes_and_blocks_formula_injection() =>
        Csv.Line("a,b", "=SUM(A1)", null).ShouldBe("\"a,b\",'=SUM(A1),");
}

public sealed class NamingTests
{
    [Theory]
    [InlineData("CreatedAtUtc", "created_at_utc")]
    [InlineData("IX_Users_Email", "ix_users_email")]
    [InlineData("Address_PostalCode", "address_postal_code")]
    [InlineData("xmin", "xmin")]
    public void Snake_case_conversion(string input, string expected) =>
        ModelConventions.ToSnakeCase(input).ShouldBe(expected);

    [Theory]
    [InlineData("Company", "Companies")]
    [InlineData("Activity", "Activities")]
    [InlineData("Day", "Days")]
    [InlineData("AuditLog", "AuditLogs")]
    [InlineData("Status", "Statuses")]
    public void Table_names_are_pluralised(string input, string expected) =>
        ModelConventions.Pluralize(input).ShouldBe(expected);
}
