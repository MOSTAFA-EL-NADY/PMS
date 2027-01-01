using FluentValidation;
using MediatR;
using NetArchTest.Rules;
using PMS.Admin.Application.Common.Security;
using PMS.Application.Common.Security;

namespace PMS.ArchitectureTests;

/// <summary>
/// The platform admin lives apart from the shops (docs/admin-app-plan.md): the shops' projects never
/// know the admin exists, the admin never uses the shops' use cases, and every admin request says
/// who may send it.
/// </summary>
public class AdminIsolationTests
{
    private static readonly Type[] AdminRequests = AdminApplicationTypes()
        .Where(t => t is { IsAbstract: false, IsInterface: false }
                    && t.GetInterfaces().Any(i => i == typeof(IRequest)
                        || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))))
        .ToArray();

    private static Type[] AdminApplicationTypes() => Assemblies.AdminApplication.GetTypes();

    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    [InlineData("Hosting")]
    [InlineData("Api")]
    public void ShopProjects_NeverKnowTheAdmin(string layer)
    {
        var assembly = layer switch
        {
            "Domain" => Assemblies.Domain,
            "Application" => Assemblies.Application,
            "Infrastructure" => Assemblies.Infrastructure,
            "Hosting" => Assemblies.Hosting,
            _ => Assemblies.Api,
        };
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOn("PMS.Admin").GetResult();
        LayerDependencyTests.AssertSuccessful(result);
    }

    [Fact]
    public void AdminApplication_UsesOnlyTheCommonPartsOfTheShopsApplication()
    {
        var result = Types.InAssembly(Assemblies.AdminApplication)
            .ShouldNot()
            .HaveDependencyOnAny("PMS.Application.Features", "PMS.Infrastructure", "PMS.Api", "PMS.Hosting", "Npgsql", "Microsoft.AspNetCore")
            .GetResult();
        LayerDependencyTests.AssertSuccessful(result);
    }

    [Fact]
    public void AdminControllers_OnlyDispatchThroughMediatR()
    {
        var result = Types.InAssembly(Assemblies.AdminApi)
            .That().ResideInNamespace("PMS.Admin.Api.Controllers")
            .ShouldNot()
            .HaveDependencyOnAny("PMS.Infrastructure", "Microsoft.EntityFrameworkCore")
            .GetResult();
        LayerDependencyTests.AssertSuccessful(result);
    }

    [Fact]
    public void ThereAreAdminRequestsToCheck() => Assert.True(AdminRequests.Length >= 6, $"Found only {AdminRequests.Length} admin requests.");

    [Fact]
    public void EveryAdminRequest_DeclaresWhoMaySendIt()
    {
        var offenders = AdminRequests.Where(t => !AdminRequestAccess.For(t).IsDeclared).Select(t => t.FullName).ToList();
        Assert.True(offenders.Count == 0,
            "Add exactly one of [PlatformAdminOnly], [AdminSignInStep] or [AllowAnonymousRequest] to: " + string.Join(", ", offenders));
    }

    [Fact]
    public void OnlyThePasswordStep_IsAnonymous_AndOnlyTheCodeSteps_TakeAStepToken()
    {
        var anonymous = AdminRequests.Where(t => AdminRequestAccess.For(t).Anonymous).Select(t => t.Name).Order().ToList();
        var steps = AdminRequests.Where(t => AdminRequestAccess.For(t).SignInStep is not null).Select(t => t.Name).Order().ToList();

        Assert.Equal(["AdminLoginCommand"], anonymous);
        Assert.Equal(["ConfirmAdminTotpSetupCommand", "StartAdminTotpSetupCommand", "VerifyAdminTotpCommand"], steps);
    }

    [Fact]
    public void ShopAccessAttributes_AreNeverOnAdminRequests()
    {
        // [RequiresPermission] / [AnyAuthenticatedUser] mean "a shop user": the admin pipeline doesn't read them.
        var misplaced = AdminApplicationTypes()
            .Where(t => t.GetCustomAttributes(false).Any(a => a is RequiresPermissionAttribute or AnyAuthenticatedUserAttribute
                or AllowedWithTemporaryPasswordAttribute))
            .Select(t => t.FullName)
            .ToList();
        Assert.True(misplaced.Count == 0, "Shop access attributes on admin types: " + string.Join(", ", misplaced));
    }

    [Fact]
    public void AdminHandlers_AndValidators_FollowTheSliceConventions()
    {
        LayerDependencyTests.AssertSuccessful(Types.InAssembly(Assemblies.AdminApplication)
            .That().ImplementInterface(typeof(IRequestHandler<,>)).Or().ImplementInterface(typeof(IRequestHandler<>))
            .Should().HaveNameMatching(@"Handler(`\d+)?$").And().ResideInNamespaceStartingWith("PMS.Admin.Application.Features.")
            .GetResult());
        LayerDependencyTests.AssertSuccessful(Types.InAssembly(Assemblies.AdminApplication)
            .That().Inherit(typeof(AbstractValidator<>))
            .Should().HaveNameMatching(@"Validator(`\d+)?$")
            .GetResult());
    }
}
