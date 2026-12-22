using FluentValidation;
using PMS.Application.Features.DesktopSystem.Common;

namespace PMS.Application.Features.DesktopSystem.ActivateLicense;

public class ActivateLicenseCommandValidator : AbstractValidator<ActivateLicenseCommand>
{
    public ActivateLicenseCommandValidator()
    {
        RuleFor(x => x.Request.License).NotEmpty().MaximumLength(DesktopLimits.LicenseFileMaxLength);
    }
}
