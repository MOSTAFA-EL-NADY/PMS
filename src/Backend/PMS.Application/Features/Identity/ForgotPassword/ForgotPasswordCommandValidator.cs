using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Identity.ForgotPassword;

public class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Request.Email).NotEmpty().EmailAddress().MaximumLength(FieldLengths.Email);
    }
}
