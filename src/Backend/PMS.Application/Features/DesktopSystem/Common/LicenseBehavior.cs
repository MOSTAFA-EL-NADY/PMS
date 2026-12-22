using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.Common;

/// <summary>
/// MediatR pipeline step after authorization: on the desktop edition, when the trial is over (or the
/// license has expired), commands that change data answer 403 <c>LICENSE.REQUIRED</c>. Queries
/// always run, so reports and lists still open and the shop's data is never held back; sign-in,
/// setup, the user's own password and language, and <see cref="AllowedWithoutLicenseAttribute"/>
/// commands (license, backup, restore) run too. Does nothing on the web edition.
/// </summary>
public sealed class LicenseBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly bool Exempt =
        !typeof(TRequest).Name.EndsWith("Command", StringComparison.Ordinal)
        || Attribute.IsDefined(typeof(TRequest), typeof(AllowedWithoutLicenseAttribute), inherit: false)
        || Attribute.IsDefined(typeof(TRequest), typeof(AllowAnonymousRequestAttribute), inherit: false)
        || Attribute.IsDefined(typeof(TRequest), typeof(AllowedWithTemporaryPasswordAttribute), inherit: false);

    private readonly IEditionInfo _edition;
    private readonly ILicenseService _license;

    public LicenseBehavior(IEditionInfo edition, ILicenseService license)
    {
        _edition = edition;
        _license = license;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (Exempt || !_edition.IsDesktop)
            return await next(cancellationToken);

        var status = await _license.GetStatusAsync(cancellationToken);
        if (!LicenseStates.CanChangeData(status.State))
            throw new ForbiddenException(ErrorCodes.License.Required,
                $"{typeof(TRequest).Name} needs a license: the trial is over or the license has expired.",
                ("state", status.State));

        return await next(cancellationToken);
    }
}
