using FluentValidation;
using PMS.Application.Features.Identity.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.Identity.ResetPassword;

public class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Request.Token).NotEmpty().MaximumLength(FieldLengths.ResetToken);
        RuleFor(x => x.Request.NewPassword).ValidPassword();
    }
}
