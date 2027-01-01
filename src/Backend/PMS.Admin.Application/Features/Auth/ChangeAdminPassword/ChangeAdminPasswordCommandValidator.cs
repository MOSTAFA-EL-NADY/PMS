using FluentValidation;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.ChangeAdminPassword;

public sealed class ChangeAdminPasswordCommandValidator : AbstractValidator<ChangeAdminPasswordCommand>
{
    public ChangeAdminPasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(PasswordRules.MaxLength);
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(PasswordRules.MinLength).MaximumLength(PasswordRules.MaxLength)
            .NotEqual(x => x.CurrentPassword, StringComparer.Ordinal)
            .WithErrorCode(ErrorCodes.Auth.PasswordUnchanged);
    }
}
