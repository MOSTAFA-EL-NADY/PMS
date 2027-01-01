using FluentValidation;
using PMS.Admin.Application.Common.Accounts;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.Common;

public static class TotpCodeRules
{
    /// <summary>Six digits (spaces the user typed between groups are dropped by the API before this).</summary>
    public static IRuleBuilderOptions<T, string> ValidTotpCode<T>(this IRuleBuilder<T, string> rule)
        => rule.NotEmpty()
            .Must(code => code.Length == AdminAccountRules.TotpCodeLength && code.All(char.IsAsciiDigit))
            .WithErrorCode(ErrorCodes.Platform.TotpInvalid);
}
