using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.ArchitectureTests;

/// <summary>
/// RBAC guard (CLAUDE.md "Every request declares who may send it"): every MediatR request says,
/// with exactly one kind of attribute, who may send it. A new command or query that forgets
/// fails here instead of shipping open to every signed-in user.
/// </summary>
public class RequestAccessConventionTests
{
    private static readonly Type[] Requests = Assemblies.Application.GetTypes()
        .Where(t => t is { IsAbstract: false, IsInterface: false }
                    && t.GetInterfaces().Any(i => i == typeof(IRequest)
                        || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))))
        .ToArray();

    [Fact]
    public void ThereAreRequestsToCheck() => Assert.True(Requests.Length > 50, $"Found only {Requests.Length} requests.");

    [Fact]
    public void EveryRequest_DeclaresWhoMaySendIt()
    {
        var offenders = Requests.Where(t => !RequestAccess.For(t).IsDeclared).Select(t => t.FullName).ToList();

        Assert.True(offenders.Count == 0,
            "Add exactly one of [RequiresPermission], [AnyAuthenticatedUser] or [AllowAnonymousRequest] to: "
            + string.Join(", ", offenders));
    }

    [Fact]
    public void OnlySignInRegistrationAndPasswordReset_AreAnonymous()
    {
        var anonymous = Requests.Where(t => RequestAccess.For(t).Anonymous).Select(t => t.Name).Order().ToList();

        // Sign-in, registration and the "forgot password" pair (no account to sign in with yet), and on
        // the desktop edition: the setup state before sign-in, restoring the shop at first-run setup
        // (refused once the PC has a shop) and the owner's password reset with the recovery key; and on
        // the web edition, PMS support's details (a suspended shop's users read them at sign-in) and the
        // public landing page's plans and prices.
        Assert.Equal(["ForgotPasswordCommand", "GetDesktopStatusQuery", "GetPublicPlansQuery", "GetSupportInfoQuery", "LoginCommand", "RecoverPasswordCommand",
            "RegisterTenantCommand", "ResetPasswordCommand", "RestoreAtSetupCommand"], anonymous);
    }

    [Fact]
    public void EveryRequiredPermission_IsAKnownKey()
    {
        var unknown = Requests
            .SelectMany(t => RequestAccess.For(t).Requirements.SelectMany(r => r).Select(key => (t.Name, key)))
            .Where(x => !Permissions.IsKnown(x.key))
            .ToList();

        Assert.True(unknown.Count == 0, "Unknown permission keys: " + string.Join(", ", unknown));
    }

    [Fact]
    public void AccessAttributes_AreOnlyOnRequests()
    {
        var misplaced = Assemblies.Application.GetTypes()
            .Where(t => !Requests.Contains(t)
                        && t.GetCustomAttributes(false).Any(a => a is RequiresPermissionAttribute
                            or AnyAuthenticatedUserAttribute or AllowAnonymousRequestAttribute
                            or AllowedWithTemporaryPasswordAttribute))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(misplaced.Count == 0, "Access attributes only work on requests: " + string.Join(", ", misplaced));
    }

    [Fact]
    public void OnlyOwnAccountRequests_WorkWithATemporaryPassword()
    {
        var allowed = Requests
            .Where(t => t.IsDefined(typeof(AllowedWithTemporaryPasswordAttribute), false))
            .Select(t => t.Name).Order().ToList();

        Assert.Equal(["ChangeMyPasswordCommand", "GetCurrentUserQuery", "UpdateMyPreferencesCommand"], allowed);
    }

    /// <summary>
    /// What still runs once a shop's subscription has expired: the renewal and support page (the user,
    /// the subscription, the user's own password and language), the browser's error reports, and
    /// offline sales made before it expired. Adding to this list opens the shop a little more: review it.
    /// </summary>
    [Fact]
    public void OnlyTheRenewalPage_WorksWhenTheSubscriptionHasExpired()
    {
        var allowed = Requests
            .Where(t => t.IsDefined(typeof(PMS.Application.Common.Subscriptions.AllowedWithoutSubscriptionAttribute), false))
            .Select(t => t.Name).Order().ToList();

        Assert.Equal(["ChangeMyPasswordCommand", "GetCurrentUserQuery", "GetMySubscriptionPaymentsQuery", "GetMySubscriptionQuery", "ReportClientErrorsCommand",
            "ReportSubscriptionPaymentCommand",
            "SyncOfflineSalesCommand", "UpdateMyPreferencesCommand"], allowed);
    }
}
