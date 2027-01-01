namespace PMS.Admin.Application.Common.Accounts;

/// <summary>Rules for platform admin accounts and their sign-in.</summary>
public static class AdminAccountRules
{
    /// <summary>Wrong passwords or codes in a row before sign-in pauses.</summary>
    public const int MaxFailedSignIns = 5;

    /// <summary>How long sign-in pauses after <see cref="MaxFailedSignIns"/> failures.</summary>
    public const int LockoutMinutes = 15;

    /// <summary>How long the step token between the password and the code lasts.</summary>
    public const int StepTokenMinutes = 5;

    /// <summary>Digits in a TOTP code.</summary>
    public const int TotpCodeLength = 6;

    /// <summary>The name the authenticator app shows next to the account.</summary>
    public const string TotpIssuer = "PMS Admin";
}
