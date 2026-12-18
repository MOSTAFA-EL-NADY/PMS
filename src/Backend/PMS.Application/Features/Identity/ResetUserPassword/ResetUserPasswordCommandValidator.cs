using FluentValidation;
using PMS.Application.Features.Identity.Common;

namespace PMS.Application.Features.Identity.ResetUserPassword;

public class ResetUserPasswordCommandValidator : AbstractValidator<ResetUserPasswordCommand>
{
    public ResetUserPasswordCommandValidator() => RuleFor(x => x.Request.Password).ValidPassword();
}
