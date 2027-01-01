namespace PMS.Admin.Application.Common.Security;

/// <summary>The two kinds of token the admin API signs (claim <see cref="KindClaim"/>).</summary>
public static class AdminTokenKinds
{
    public const string KindClaim = "kind";
    public const string PurposeClaim = "purpose";

    /// <summary>A signed-in admin, after the password and the code.</summary>
    public const string Session = "session";
    /// <summary>The password was right; the two-factor step (<see cref="AdminTokenPurposes"/>) is next.</summary>
    public const string Step = "step";

    /// <summary>The role every admin token carries, so log lines show who is on the admin API.</summary>
    public const string Role = "platform-admin";
}

/// <summary>What a step token may be used for.</summary>
public static class AdminTokenPurposes
{
    /// <summary>First sign-in: scan the QR code and confirm it with a code.</summary>
    public const string TotpSetup = "totpSetup";
    /// <summary>Every later sign-in: type the code from the authenticator app.</summary>
    public const string TotpVerify = "totpVerify";
}
