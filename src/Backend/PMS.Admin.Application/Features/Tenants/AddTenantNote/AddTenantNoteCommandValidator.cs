using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Tenants.AddTenantNote;

public sealed class AddTenantNoteCommandValidator : AbstractValidator<AddTenantNoteCommand>
{
    // NotEmpty also refuses a note of spaces only.
    public AddTenantNoteCommandValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(FieldLengths.AdminNote);
}
