using FluentValidation;
using PMS.Application.Common.Desktop;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreUploadedBackup;

public class RestoreUploadedBackupCommandValidator : AbstractValidator<RestoreUploadedBackupCommand>
{
    public RestoreUploadedBackupCommandValidator()
    {
        RuleFor(x => x.RecoveryKey).NotEmpty().MaximumLength(RecoveryKeys.MaxTypedLength);
        RuleFor(x => x.SizeBytes).GreaterThan(0).WithErrorCode(ErrorCodes.Desktop.BackupInvalid);
    }
}
