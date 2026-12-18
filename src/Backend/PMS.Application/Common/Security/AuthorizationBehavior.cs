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

    private readonly ICurrentUserPermissions _permissions;

    public AuthorizationBehavior(ICurrentUserPermissions permissions) => _permissions = permissions;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (Access.Anonymous && Access.IsDeclared)
            return await next(cancellationToken);

        // Even "any signed-in user" requests confirm the user still exists and is active.
        var granted = await _permissions.GetAsync(cancellationToken);

        if (!Access.IsDeclared)
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden,
                $"{typeof(TRequest).Name} does not declare who may send it.");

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
