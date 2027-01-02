using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Settings.UpdatePlatformSettings;

public sealed class UpdatePlatformSettingsCommandValidator : AbstractValidator<UpdatePlatformSettingsCommand>
{
    public UpdatePlatformSettingsCommandValidator()
    {
        RuleFor(x => x.TrialDays).InclusiveBetween(1, SubscriptionRules.MaxDays);
        RuleFor(x => x.GraceDays).InclusiveBetween(0, SubscriptionRules.MaxDays);
        RuleFor(x => x.InstaPayAccount).MaximumLength(FieldLengths.PaymentAccount);
        RuleFor(x => x.VodafoneCashNumber).MaximumLength(FieldLengths.Phone);
        RuleFor(x => x.PaymentAccountName).MaximumLength(FieldLengths.PaymentAccountName);
        RuleFor(x => x.SupportPhone).MaximumLength(FieldLengths.Phone);
        RuleFor(x => x.SupportWhatsApp).MaximumLength(FieldLengths.Phone);
        RuleFor(x => x.SupportEmail).MaximumLength(FieldLengths.Email).EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.SupportEmail));
    }
}
