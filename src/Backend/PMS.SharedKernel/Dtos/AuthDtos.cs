using PMS.SharedKernel.Common;
namespace PMS.SharedKernel.Dtos;

public class RegisterRequest
{
    public string OrganizationName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string? StoreName { get; set; }
    public string? ContactPhone { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    /// <summary>Language the admin picked on the register screen; defaults to English.</summary>
    public string? PreferredLanguage { get; set; }
    /// <summary>The business's main IANA time zone; the register screen sends the browser's. Default <c>Africa/Cairo</c>.</summary>
    public string? TimeZone { get; set; }
    /// <summary>Web edition: the cycle picked on the landing page (<c>monthly</c> or <c>yearly</c>), kept on the trial. Default monthly.</summary>
    public string? BillingCycle { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    /// <summary>Optional tenant slug to disambiguate when an email exists in multiple tenants.</summary>
    public string? TenantSlug { get; set; }
}

public class UserDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    /// <summary>The role's stable code (<c>RoleCodes</c>); the UI translates it under <c>roles.*</c>.</summary>
    public string Role { get; set; } = string.Empty;
    /// <summary>
    /// What this user may do (<c>Permissions</c> keys), for showing and hiding screens and buttons.
    /// The API checks every request itself; this list is never what grants access.
    /// </summary>
    public List<string> Permissions { get; set; } = new();
    /// <summary>The password was set by someone else; the UI asks for a new one before anything else.</summary>
    public bool MustChangePassword { get; set; }
    public Guid TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public Guid? StoreId { get; set; }
    public string PreferredLanguage { get; set; } = SupportedLanguages.Default;
    /// <summary>The tenant's single currency (ISO 4217); the UI formats every amount with it.</summary>
    public string CurrencyCode { get; set; } = "USD";
    /// <summary>The tenant's main IANA time zone: the UI shows dates in it and builds "all branches" days with it.</summary>
    public string TimeZone { get; set; } = string.Empty;
    /// <summary>Where the shop's subscription stands (web edition); null on the desktop edition and in the sign-in answer (the app reads it from <c>/me</c>).</summary>
    public SubscriptionStatusDto? Subscription { get; set; }
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class UpdatePreferencesRequest
{
    public string PreferredLanguage { get; set; } = string.Empty;
}

public class AuthResultDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public UserDto User { get; set; } = new();
}

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}

/// <summary>A new password with the token from a "forgot password" email.</summary>
public class ResetPasswordWithTokenRequest
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}
