using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Subscriptions.ExtendSubscription;

public sealed class ExtendSubscriptionCommandValidator : AbstractValidator<ExtendSubscriptionCommand>
{
    /// <summary>The earliest end date the panel takes (a typo guard, not a business rule).</summary>
    public static readonly DateOnly EarliestUntil = new(2020, 1, 1);

    public ExtendSubscriptionCommandValidator()
    {
        RuleFor(x => x)
            .Must(x => (x.Months is null) != (x.Until is null))
            .WithName("months")
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        RuleFor(x => x.Months!.Value)
            .InclusiveBetween(1, SubscriptionRules.MaxExtendMonths)
            .When(x => x.Months is not null)
            .WithName("months");
        RuleFor(x => x.Until!.Value)
            .GreaterThanOrEqualTo(EarliestUntil)
            .When(x => x.Until is not null)
            .WithName("until");
        RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
    }
}
