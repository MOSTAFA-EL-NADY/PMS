using MediatR;
using PMS.Application.Common.Exceptions;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Security;

/// <summary>
/// MediatR pipeline step, registered before validation: checks that the signed-in user may send
/// the request (its <see cref="RequiresPermissionAttribute"/>s), so nobody learns a request's
/// validation rules or reaches its handler without the permission. Fails closed: a request that
/// declares no access at all is refused, and the architecture tests keep that from shipping.
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // Read once per request type, not per call.
    private static readonly RequestAccess Access = RequestAccess.For(typeof(TRequest));
    private static readonly bool AllowedWithTemporaryPassword =
        Attribute.IsDefined(typeof(TRequest), typeof(AllowedWithTemporaryPasswordAttribute), inherit: false);

    private readonly ICurrentUserPermissions _permissions;

    public AuthorizationBehavior(ICurrentUserPermissions permissions) => _permissions = permissions;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (Access.Anonymous && Access.IsDeclared)
            return await next(cancellationToken);

        // Even "any signed-in user" requests confirm the user still exists and is active.
        var access = await _permissions.GetAccessAsync(cancellationToken);
        var granted = access.Permissions;

        if (!Access.IsDeclared)
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden,
                $"{typeof(TRequest).Name} does not declare who may send it.");

        // Someone else chose this password: nothing but changing it until the user does.
        if (access.MustChangePassword && !AllowedWithTemporaryPassword)
            throw new ForbiddenException(ErrorCodes.Auth.PasswordChangeRequired,
                "Change the temporary password before doing anything else.");

        if (!Access.Allows(granted))
        {
            var missing = Access.FirstUnmet(granted) ?? [];
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden,
                $"Missing permission for {typeof(TRequest).Name}: {string.Join(" or ", missing)}.",
                ("permission", string.Join(",", missing)));
        }

        return await next(cancellationToken);
    }
}
