using FluentValidation;
using PMS.Application.Common.Desktop;
using PMS.Application.Features.Identity.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.DesktopSystem.RecoverPassword;

public class RecoverPasswordCommandValidator : AbstractValidator<RecoverPasswordCommand>
{
    public RecoverPasswordCommandValidator()
    {
        RuleFor(x => x.Request.Email).NotEmpty().MaximumLength(FieldLengths.Email).EmailAddress();
        RuleFor(x => x.Request.RecoveryKey).NotEmpty().MaximumLength(RecoveryKeys.MaxTypedLength);
        RuleFor(x => x.Request.NewPassword).ValidPassword();
    }
}
