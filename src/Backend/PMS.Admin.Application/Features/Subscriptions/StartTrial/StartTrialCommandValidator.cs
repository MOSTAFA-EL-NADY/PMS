using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Subscriptions.StartTrial;

public sealed class StartTrialCommandValidator : AbstractValidator<StartTrialCommand>
{
    public StartTrialCommandValidator()
    {
        RuleFor(x => x.Days).InclusiveBetween(1, SubscriptionRules.MaxDays);
        RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
    }
}
