namespace PMS.Admin.Application.Common.Security;

/// <summary>
/// Only a signed-in platform admin may send the request: a session token from the admin API's own
/// key, after the password and the two-factor code, for an active account whose session is current.
/// Checked by <see cref="AdminAuthorizationBehavior{TRequest,TResponse}"/> before validation.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PlatformAdminOnlyAttribute : Attribute;

/// <summary>
/// A step of signing in, between the password and the two-factor code: needs the short-lived step
/// token that the password step gave for <see cref="Purpose"/> (<see cref="AdminTokenPurposes"/>),
/// and nothing else opens with that token.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AdminSignInStepAttribute : Attribute
{
    public string Purpose { get; }

    public AdminSignInStepAttribute(string purpose) => Purpose = purpose;
}
