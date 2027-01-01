using System.Text.Json;
using PMS.Admin.Application.Common.Security;
using PMS.Domain.Entities;

namespace PMS.Admin.Application.Common.Audit;

/// <summary>
/// Builds <c>PlatformAuditLog</c> rows. Add the row in the same save as the change it describes, so
/// the log and the data never disagree. Details are ids and codes only, never personal data.
/// </summary>
public static class PlatformAudit
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static PlatformAuditEntry Entry(string action, ICurrentAdmin by, Guid? tenantId = null, Guid? targetId = null, object? details = null)
        => Entry(action, by.AdminId, by.IpAddress, tenantId, targetId, details);

    public static PlatformAuditEntry Entry(string action, Guid? adminId, string? ipAddress,
        Guid? tenantId = null, Guid? targetId = null, object? details = null) => new()
    {
        Action = action,
        AdminId = adminId,
        IpAddress = ipAddress,
        TenantId = tenantId,
        TargetId = targetId,
        Details = details is null ? null : JsonSerializer.Serialize(details, Json),
    };
}
