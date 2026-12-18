using FluentValidation;
using PMS.Application.Features.Identity.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Identity.ChangeMyPassword;

public class ChangeMyPasswordCommandValidator : AbstractValidator<ChangeMyPasswordCommand>
{
    public ChangeMyPasswordCommandValidator()
    {
        RuleFor(x => x.Request.CurrentPassword).NotEmpty();
        RuleFor(x => x.Request.NewPassword).ValidPassword()
            .NotEqual(x => x.Request.CurrentPassword, StringComparer.Ordinal)
            .WithErrorCode(ErrorCodes.Auth.PasswordUnchanged);
    }
}
