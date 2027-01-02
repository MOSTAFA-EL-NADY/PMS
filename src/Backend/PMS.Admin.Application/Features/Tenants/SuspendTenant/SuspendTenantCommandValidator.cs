using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.SuspendTenant;

public sealed class SuspendTenantCommandValidator : AbstractValidator<SuspendTenantCommand>
{
    public SuspendTenantCommandValidator()
    {
        RuleFor(x => x.ReasonCode).NotEmpty()
            .Must(code => TenantSuspendReasons.All.Contains(code))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
    }
}
