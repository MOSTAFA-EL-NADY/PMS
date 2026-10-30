namespace PMS.Application.Features.Identity.RegisterTenant;

/// <summary>Rules and defaults for tenant registration and user accounts.</summary>
public static class AccountRules
{
    public const int MinPasswordLength = 8;

    /// <summary>Name of the first store when registration doesn't give one.</summary>
    public const string DefaultStoreName = "Main Store";
}
