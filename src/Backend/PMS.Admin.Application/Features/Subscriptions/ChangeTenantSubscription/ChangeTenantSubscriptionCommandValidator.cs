using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Subscriptions.ChangeTenantSubscription;

public sealed class ChangeTenantSubscriptionCommandValidator : AbstractValidator<ChangeTenantSubscriptionCommand>
{
    public ChangeTenantSubscriptionCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Cycle).NotEmpty()
            .Must(c => BillingCycles.All.Contains(c))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
    }
}
