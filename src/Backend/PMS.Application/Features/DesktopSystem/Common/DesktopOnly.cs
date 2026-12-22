using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.DesktopSystem.Common;

/// <summary>Handlers of this module answer 404 on the web edition (the controller does too).</summary>
public static class DesktopOnly
{
    public static void Ensure(IEditionInfo edition)
    {
        if (!edition.IsDesktop)
            throw new NotFoundException(ErrorCodes.Desktop.NotAvailable, "Only the desktop edition has this.");
    }
}
