using NetArchTest.Rules;

namespace PMS.ArchitectureTests;

/// <summary>
/// One codebase, two editions (docs/desktop-implementation-plan.md): the desktop edition's machinery
/// (its PostgreSQL, backups, license, secrets) lives in <c>*.Desktop</c> namespaces and only the
/// desktop composition root (<c>PMS.Api.Desktop</c>) wires it in. Everything else asks
/// <c>IEditionInfo</c>, so a web change can't quietly start depending on desktop code.
/// </summary>
public class EditionIsolationTests
{
    [Fact]
    public void OnlyDesktopNamespaces_UseTheDesktopInfrastructure()
    {
        var result = Types.InAssemblies([Assemblies.Infrastructure, Assemblies.Api])
            .That().DoNotResideInNamespace("PMS.Infrastructure.Desktop")
            .And().DoNotResideInNamespace("PMS.Api.Desktop")
            .ShouldNot().HaveDependencyOn("PMS.Infrastructure.Desktop")
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Only PMS.Api.Desktop may use PMS.Infrastructure.Desktop: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void DesktopInfrastructure_DoesNotDependOnTheApi()
    {
        var result = Types.InAssembly(Assemblies.Infrastructure)
            .That().ResideInNamespace("PMS.Infrastructure.Desktop")
            .ShouldNot().HaveDependencyOn("PMS.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }
}
