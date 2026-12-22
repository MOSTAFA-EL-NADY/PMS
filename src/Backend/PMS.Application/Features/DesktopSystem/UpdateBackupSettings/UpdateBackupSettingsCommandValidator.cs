using FluentValidation;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.DesktopSystem.UpdateBackupSettings;

public class UpdateBackupSettingsCommandValidator : AbstractValidator<UpdateBackupSettingsCommand>
{
    public UpdateBackupSettingsCommandValidator()
    {
        RuleFor(x => x.Request.CopyFolder)
            .MaximumLength(DesktopLimits.FolderPathMaxLength)
            // A full path (E:\Backups, /media/usb): a relative one would land next to the program.
            .Must(folder => string.IsNullOrWhiteSpace(folder) || Path.IsPathFullyQualified(folder.Trim()))
            .WithErrorCode(ErrorCodes.Validation.InvalidFormat);
    }
}
