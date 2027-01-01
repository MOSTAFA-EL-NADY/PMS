using PMS.Domain.Common;

namespace PMS.Application.Features.Identity.Common;

/// <summary>Rules and defaults for tenant registration and user accounts.</summary>
public static class AccountRules
{
    public const int MinPasswordLength = PasswordRules.MinLength;

    /// <summary>Upper bound on a password (hashing cost), well above any real one.</summary>
    public const int MaxPasswordLength = PasswordRules.MaxLength;

    /// <summary>How often a registration is tried when another business takes its slug at the same moment.</summary>
    public const int RegistrationAttempts = 5;

    /// <summary>Name of the first store when registration doesn't give one.</summary>
    public const string DefaultStoreName = "Main Store";
}
