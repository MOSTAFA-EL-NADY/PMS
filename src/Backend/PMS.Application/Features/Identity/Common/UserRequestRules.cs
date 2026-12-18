using FluentValidation;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.Common;

/// <summary>Validation shared by the create and edit user requests.</summary>
public static class UserRequestRules
{
    public static IRuleBuilderOptions<T, string> ValidUsername<T>(this IRuleBuilder<T, string> rule)
        => rule.NotEmpty().MaximumLength(FieldLengths.Username);

    public static IRuleBuilderOptions<T, string> ValidRole<T>(this IRuleBuilder<T, string> rule)
        => rule.NotEmpty()
            .Must(role => RoleCodes.System.Contains(role))
            .WithErrorCode(ErrorCodes.Role.NotFound)
            .WithState((_, role) => new Dictionary<string, object?> { ["role"] = role });

    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> rule)
        => rule.NotEmpty().MinimumLength(AccountRules.MinPasswordLength).MaximumLength(AccountRules.MaxPasswordLength);

    public static IRuleBuilderOptions<T, string?> ValidLanguage<T>(this IRuleBuilder<T, string?> rule)
        => rule.Must(language => string.IsNullOrWhiteSpace(language) || SupportedLanguages.IsSupported(language))
            .WithMessage($"Language must be one of: {string.Join(", ", SupportedLanguages.All)}.")
            .WithErrorCode(ErrorCodes.User.UnsupportedLanguage);

    /// <summary>A cashier works at one branch (decision 2).</summary>
    public static IRuleBuilderOptions<T, Guid?> StoreForRole<T>(this IRuleBuilder<T, Guid?> rule, Func<T, string> role)
        => rule.NotNull()
            .WithErrorCode(ErrorCodes.User.StoreRequired)
            .When(x => UserAccounts.NeedsStore(role(x)));
}
