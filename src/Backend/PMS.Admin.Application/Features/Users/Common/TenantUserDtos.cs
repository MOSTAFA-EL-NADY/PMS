namespace PMS.Admin.Application.Features.Users.Common;

/// <summary>One of a shop's users as the admin sees them. <see cref="RoleCode"/> is a <c>RoleCodes</c> value.</summary>
public sealed record TenantUserDto(
    Guid Id, string Username, string Email, string RoleCode, string? StoreName, bool IsActive, DateTime? LastLoginAt, DateTime CreatedAt);

/// <summary>A user found by email across every shop, with their shop. <see cref="TenantState"/> is a <c>TenantStates</c> code.</summary>
public sealed record UserSearchResultDto(
    Guid Id, string Username, string Email, string RoleCode, bool IsActive, Guid TenantId, string TenantName, string TenantState);
