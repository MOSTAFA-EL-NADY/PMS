namespace PMS.Application.Common.Security;

/// <summary>
/// The request needs one of <see cref="AnyOf"/>. Put several attributes on a request when it needs
/// several permissions together: every attribute must be satisfied. Checked by
/// <see cref="AuthorizationBehavior{TRequest,TResponse}"/> before validation and the handler.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RequiresPermissionAttribute : Attribute
{
    public IReadOnlyList<string> AnyOf { get; }

    public RequiresPermissionAttribute(string permission, params string[] orAnyOf)
        => AnyOf = [permission, .. orAnyOf];
}

/// <summary>
/// Any active, signed-in user of the tenant may send the request: their own profile, and lookups
/// every screen needs (stores, categories, the default tax rate). Saying so is deliberate; a request
/// with no access attribute at all is refused.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AnyAuthenticatedUserAttribute : Attribute;

/// <summary>No signed-in user needed: login and registration only.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowAnonymousRequestAttribute : Attribute;

/// <summary>
/// The request also works while the user still has a temporary password (their own profile,
/// language and the password change itself). Every other request answers 403
/// <c>AUTH.PASSWORD_CHANGE_REQUIRED</c> until the password is changed.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowedWithTemporaryPasswordAttribute : Attribute;
