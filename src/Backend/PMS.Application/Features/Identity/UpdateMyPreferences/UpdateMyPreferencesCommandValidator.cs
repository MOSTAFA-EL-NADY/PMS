using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Identity.UpdateMyPreferences;

public class UpdateMyPreferencesCommandValidator : AbstractValidator<UpdateMyPreferencesCommand>
{
    public UpdateMyPreferencesCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.PreferredLanguage)
            .NotEmpty()
            .Must(SupportedLanguages.IsSupported)
            .WithMessage($"Language must be one of: {string.Join(", ", SupportedLanguages.All)}.")
            .WithErrorCode(ErrorCodes.User.UnsupportedLanguage);
    }
}
