using FluentValidation;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.ConfirmTotpSetup;

public sealed class ConfirmAdminTotpSetupCommandValidator : AbstractValidator<ConfirmAdminTotpSetupCommand>
{
    public ConfirmAdminTotpSetupCommandValidator() => RuleFor(x => x.Code).ValidTotpCode();
}
