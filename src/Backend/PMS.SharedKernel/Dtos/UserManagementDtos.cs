using PMS.SharedKernel.Common;

namespace PMS.SharedKernel.Dtos;

/// <summary>A row of the Users screen.</summary>
public class UserSummaryDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    /// <summary>Role code (<c>RoleCodes</c>), translated under <c>roles.*</c>.</summary>
    public string Role { get; set; } = string.Empty;
    /// <summary>The user's branch; null means every branch.</summary>
    public Guid? StoreId { get; set; }
    public string? StoreName { get; set; }
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public string PreferredLanguage { get; set; } = SupportedLanguages.Default;
    /// <summary>Whether the signed-in user may edit, disable or reset this user (a manager: cashiers only).</summary>
    public bool CanManage { get; set; }
}

public class CreateUserRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    /// <summary>A temporary password; the user must change it when they first sign in.</summary>
    public string Password { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public Guid? StoreId { get; set; }
    public string? PreferredLanguage { get; set; }
}

public class UpdateUserRequest
{
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public Guid? StoreId { get; set; }
    public string PreferredLanguage { get; set; } = SupportedLanguages.Default;
}

public class SetUserActiveRequest
{
    public bool IsActive { get; set; }
}

public class ResetPasswordRequest
{
    /// <summary>The new temporary password; the user must change it when they next sign in.</summary>
    public string Password { get; set; } = string.Empty;
}

/// <summary>A role and what it may do, for the Users screen.</summary>
public class RoleDto
{
    public Guid Id { get; set; }
    /// <summary>Role code (<c>RoleCodes</c>).</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>Permission keys, sorted; translated under <c>permissions.*</c>.</summary>
    public List<string> Permissions { get; set; } = new();
    /// <summary>Whether the signed-in user may give this role to someone.</summary>
    public bool Assignable { get; set; }
}
