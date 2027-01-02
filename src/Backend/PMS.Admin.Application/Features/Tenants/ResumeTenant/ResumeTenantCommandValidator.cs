using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Tenants.ResumeTenant;

public sealed class ResumeTenantCommandValidator : AbstractValidator<ResumeTenantCommand>
{
    public ResumeTenantCommandValidator() => RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
}
