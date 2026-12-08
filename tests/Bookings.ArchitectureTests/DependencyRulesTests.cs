using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Bookings.ArchitectureTests;

public sealed class DependencyRulesTests
{
    [Theory]
    [InlineData("Bookings.Domain")]
    [InlineData("Bookings.Contracts")]
    public void Core_assemblies_only_depend_on_themselves_and_the_BCL(string assemblyName)
    {
        var types = LoadTypes(assemblyName);
        var result = types.Should().OnlyHaveDependenciesOn(assemblyName, "System").GetResult();

        AssertRule(result, assemblyName, "Only the assembly itself and the BCL are allowed.");
    }

    [Fact]
    public void Application_only_depends_on_Domain_among_solution_projects()
    {
        AssertNoDependencies("Bookings.Application",
            "Bookings.Api", "Bookings.Infrastructure", "Bookings.Notifications.Worker",
            "Bookings.Contracts", "Bookings.Observability",
            "Microsoft.EntityFrameworkCore", "Npgsql", "RabbitMQ", "Microsoft.AspNetCore", "OpenTelemetry");
    }

    [Fact]
    public void Observability_is_independent_of_business_layers()
    {
        AssertNoDependencies("Bookings.Observability",
            "Bookings.Domain", "Bookings.Application", "Bookings.Infrastructure",
            "Bookings.Api", "Bookings.Notifications.Worker", "Bookings.Contracts");
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_Api_or_Worker()
    {
        AssertNoDependencies("Bookings.Infrastructure", "Bookings.Api", "Bookings.Notifications.Worker");
    }

    [Fact]
    public void Worker_only_depends_on_Contracts_and_Observability_among_solution_projects()
    {
        AssertNoDependencies("Bookings.Notifications.Worker",
            "Bookings.Domain", "Bookings.Application", "Bookings.Infrastructure", "Bookings.Api",
            "Bookings.Realtime", "Microsoft.AspNetCore");
    }

    [Fact]
    public void Realtime_is_independent_of_business_processing_and_persistence()
    {
        AssertNoDependencies("Bookings.Realtime", "Bookings.Domain", "Bookings.Application",
            "Bookings.Infrastructure", "Bookings.Api", "Bookings.Notifications.Worker", "Microsoft.EntityFrameworkCore", "Npgsql");
    }

    private static Types LoadTypes(string assemblyName)
    {
        var types = Types.InAssembly(Assembly.Load(assemblyName));
        Assert.NotEmpty(types.GetTypes());
        return types;
    }

    private static void AssertNoDependencies(string assemblyName, params string[] forbidden)
    {
        var result = LoadTypes(assemblyName).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        AssertRule(result, assemblyName, $"Forbidden dependencies: {string.Join(", ", forbidden)}.");
    }

    private static void AssertRule(TestResult result, string assemblyName, string rule)
    {
        var failingTypes = string.Join(", ", result.FailingTypeNames ?? []);
        Assert.True(result.IsSuccessful, $"{assemblyName}: {rule} Offending types: {failingTypes}");
    }
}
