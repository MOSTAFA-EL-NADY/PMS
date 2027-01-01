using FluentValidation;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.VerifyTotp;

public sealed class VerifyAdminTotpCommandValidator : AbstractValidator<VerifyAdminTotpCommand>
{
    public VerifyAdminTotpCommandValidator() => RuleFor(x => x.Code).ValidTotpCode();
}
