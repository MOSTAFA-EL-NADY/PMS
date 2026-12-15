using NetArchTest.Rules;

namespace PMS.ArchitectureTests;

/// <summary>
/// Enforces the dependency flow in CLAUDE.md: Api → Application → Domain ← Infrastructure.
/// Application may use EF Core's IQueryable extensions (AnyAsync, IgnoreQueryFilters),
/// but never ApplicationDbContext or anything else in PMS.Infrastructure.
/// </summary>
public class LayerDependencyTests
{
    [Fact]
    public void Domain_DependsOnNoOuterLayerOrFramework()
    {
        var result = Types.InAssembly(Assemblies.Domain)
            .ShouldNot()
            .HaveDependencyOnAny(
                "PMS.Application",
                "PMS.Infrastructure",
                "PMS.Api",
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Npgsql")
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Application_DoesNotDependOnInfrastructureOrApi()
    {
        var result = Types.InAssembly(Assemblies.Application)
            .ShouldNot()
            .HaveDependencyOnAny("PMS.Infrastructure", "PMS.Api", "Npgsql", "Microsoft.AspNetCore")
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Controllers_OnlyDispatchThroughMediatR_NeverTouchInfrastructure()
    {
        var result = Types.InAssembly(Assemblies.Api)
            .That().ResideInNamespace("PMS.Api.Controllers")
            .ShouldNot()
            .HaveDependencyOnAny("PMS.Infrastructure", "Microsoft.EntityFrameworkCore")
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnApi()
    {
        var result = Types.InAssembly(Assemblies.Infrastructure)
            .ShouldNot()
            .HaveDependencyOn("PMS.Api")
            .GetResult();

        AssertSuccessful(result);
    }

    internal static void AssertSuccessful(TestResult result)
    {
        var offenders = result.FailingTypeNames ?? Array.Empty<string>();
        Assert.True(result.IsSuccessful, "Architecture rule broken by: " + string.Join(", ", offenders));
    }
}
