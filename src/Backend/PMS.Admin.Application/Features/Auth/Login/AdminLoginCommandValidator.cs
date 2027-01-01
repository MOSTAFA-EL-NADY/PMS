using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Auth.Login;

public sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    public AdminLoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(FieldLengths.Email);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(PasswordRules.MaxLength);
    }
}
