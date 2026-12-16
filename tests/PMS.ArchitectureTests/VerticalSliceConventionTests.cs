using FluentValidation;
using MediatR;
using NetArchTest.Rules;

namespace PMS.ArchitectureTests;

/// <summary>
/// Enforces the use-case folder rules in CLAUDE.md: Features/&lt;Feature&gt;/&lt;UseCase&gt;/,
/// no Commands/Queries/Handlers folders, files and classes named after what they are.
/// </summary>
public class VerticalSliceConventionTests
{
    [Fact]
    public void Application_HasNoLayerStyleFolders()
    {
        var forbidden = new[] { ".Commands", ".Queries", ".Handlers" };

        var offenders = Assemblies.Application.GetTypes()
            .Where(t => t.Namespace is not null && forbidden.Any(f => t.Namespace.Contains(f + ".") || t.Namespace.EndsWith(f)))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0, "Use-case folders only, found: " + string.Join(", ", offenders));
    }

    [Fact]
    public void RequestHandlers_AreNamedHandler()
    {
        var result = Types.InAssembly(Assemblies.Application)
            .That().ImplementInterface(typeof(IRequestHandler<,>))
            .Or().ImplementInterface(typeof(IRequestHandler<>))
            .Should().HaveNameMatching(@"Handler(`\d+)?$")  // `1 = generic arity
            .GetResult();

        LayerDependencyTests.AssertSuccessful(result);
    }

    [Fact]
    public void Validators_AreNamedValidator()
    {
        var result = Types.InAssembly(Assemblies.Application)
            .That().Inherit(typeof(AbstractValidator<>))
            .Should().HaveNameMatching(@"Validator(`\d+)?$")  // `1 = generic arity
            .GetResult();

        LayerDependencyTests.AssertSuccessful(result);
    }

    [Fact]
    public void RequestHandlers_LiveInsideAFeatureFolder()
    {
        var result = Types.InAssembly(Assemblies.Application)
            .That().ImplementInterface(typeof(IRequestHandler<,>))
            .Or().ImplementInterface(typeof(IRequestHandler<>))
            .Should().ResideInNamespaceStartingWith("PMS.Application.Features.")
            .GetResult();

        LayerDependencyTests.AssertSuccessful(result);
    }
}
