namespace PMS.Domain.Common;

/// <summary>Password lengths for every account: shop users and platform admins alike.</summary>
public static class PasswordRules
{
    public const int MinLength = 8;

    /// <summary>Upper bound on a password (hashing cost), well above any real one.</summary>
    public const int MaxLength = 128;
}
