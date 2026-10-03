using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Identity.Commands;

public class RegisterTenantCommandValidator : AbstractValidator<RegisterTenantCommand>
{
    public RegisterTenantCommandValidator()
    {
        RuleFor(x => x.Request.OrganizationName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Request.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.Request.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Request.PreferredLanguage)
            .Must(SupportedLanguages.IsSupported)
            .When(x => !string.IsNullOrWhiteSpace(x.Request.PreferredLanguage))
            .WithMessage($"Language must be one of: {string.Join(", ", SupportedLanguages.All)}.")
            .WithErrorCode(ErrorCodes.User.UnsupportedLanguage);
    }
}
