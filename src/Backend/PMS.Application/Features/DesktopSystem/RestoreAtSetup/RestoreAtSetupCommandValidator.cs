using FluentValidation;
using PMS.Application.Common.Desktop;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreAtSetup;

public class RestoreAtSetupCommandValidator : AbstractValidator<RestoreAtSetupCommand>
{
    public RestoreAtSetupCommandValidator()
    {
        RuleFor(x => x.RecoveryKey).NotEmpty().MaximumLength(RecoveryKeys.MaxTypedLength);
        RuleFor(x => x.SizeBytes).GreaterThan(0).WithErrorCode(ErrorCodes.Desktop.BackupInvalid);
    }
}
