using FluentValidation;
using PMS.Application.Features.DesktopSystem.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreBackup;

public class RestoreBackupCommandValidator : AbstractValidator<RestoreBackupCommand>
{
    public RestoreBackupCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(DesktopLimits.BackupNameMaxLength);
    }
}
