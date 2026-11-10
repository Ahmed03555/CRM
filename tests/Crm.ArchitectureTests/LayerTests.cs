using System.Reflection;
using Crm.Application.Abstractions.Messaging;
using FluentValidation;
using NetArchTest.Rules;

namespace Crm.ArchitectureTests;

/// <summary>
/// Clean Architecture rules enforced by the build: if someone references EF Core from the
/// domain or calls Infrastructure from a handler, CI fails. Keeps the codebase scalable.
/// </summary>
public sealed class LayerTests
{
    private static readonly Assembly Domain = typeof(Crm.Domain.Common.Entity).Assembly;
    private static readonly Assembly Application = typeof(Crm.Application.DependencyInjection).Assembly;
    private static readonly Assembly Infrastructure = typeof(Crm.Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void Domain_depends_on_nothing_else()
    {
        var result = Types.InAssembly(Domain).ShouldNot()
            .HaveDependencyOnAny("Crm.Application", "Crm.Infrastructure", "Crm.Api", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Application_does_not_depend_on_outer_layers()
    {
        var result = Types.InAssembly(Application).ShouldNot()
            .HaveDependencyOnAny("Crm.Infrastructure", "Crm.Api", "Microsoft.AspNetCore", "StackExchange.Redis", "Hangfire", "Microsoft.EntityFrameworkCore.SqlServer", "Microsoft.Data.SqlClient")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        var result = Types.InAssembly(Infrastructure).ShouldNot().HaveDependencyOn("Crm.Api").GetResult();
        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Handlers_are_internal_and_sealed()
    {
        var result = Types.InAssembly(Application)
            .That().ImplementInterface(typeof(MediatR.IRequestHandler<,>)).And().AreClasses()
            .Should().BeSealed().And().NotBePublic()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Validators_are_internal_and_sealed()
    {
        var result = Types.InAssembly(Application)
            .That().Inherit(typeof(AbstractValidator<>))
            .Should().BeSealed().And().NotBePublic()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Commands_and_queries_follow_naming_convention()
    {
        var commands = Types.InAssembly(Application).That().ImplementInterface(typeof(IBaseCommand)).And().AreClasses()
            .Should().HaveNameEndingWith("Command").GetResult();
        var queries = Types.InAssembly(Application).That().ImplementInterface(typeof(IQuery<>)).And().AreClasses()
            .Should().HaveNameEndingWith("Query").GetResult();

        commands.IsSuccessful.ShouldBeTrue(Failing(commands));
        queries.IsSuccessful.ShouldBeTrue(Failing(queries));
    }

    [Fact]
    public void Every_command_has_its_handler_in_a_separate_type()
    {
        var requestTypes = Application.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } &&
                        t.GetInterfaces().Any(i => i == typeof(IBaseCommand) || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>))));

        var handled = Application.GetTypes()
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<,>))
            .Select(i => i.GetGenericArguments()[0])
            .ToHashSet();

        requestTypes.Where(t => !handled.Contains(t)).Select(t => t.Name).ShouldBeEmpty();
    }

    private static string Failing(TestResult result) =>
        "Violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
