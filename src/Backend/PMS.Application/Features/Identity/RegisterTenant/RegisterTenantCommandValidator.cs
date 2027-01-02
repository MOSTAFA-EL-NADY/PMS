using FluentValidation;
using PMS.Application.Features.Identity.Common;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Identity.RegisterTenant;

public class RegisterTenantCommandValidator : AbstractValidator<RegisterTenantCommand>
{
    public RegisterTenantCommandValidator()
    {
        RuleFor(x => x.Request.OrganizationName).NotEmpty().MaximumLength(FieldLengths.TenantName);
        RuleFor(x => x.Request.Email).NotEmpty().EmailAddress().MaximumLength(FieldLengths.Email);
        RuleFor(x => x.Request.Password).ValidPassword();
        RuleFor(x => x.Request.CurrencyCode).NotEmpty().Length(FieldLengths.CurrencyCode);
        RuleFor(x => x.Request.FullName).MaximumLength(FieldLengths.Username);
        RuleFor(x => x.Request.StoreName).MaximumLength(FieldLengths.StoreName);
        RuleFor(x => x.Request.PreferredLanguage)
            .Must(SupportedLanguages.IsSupported)
            .When(x => !string.IsNullOrWhiteSpace(x.Request.PreferredLanguage))
            .WithMessage($"Language must be one of: {string.Join(", ", SupportedLanguages.All)}.")
            .WithErrorCode(ErrorCodes.User.UnsupportedLanguage);
        RuleFor(x => x.Request.BillingCycle)
            .Must(c => BillingCycles.Paid.Contains(c!))
            .When(x => x.Request.BillingCycle is not null)
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
    }
}
