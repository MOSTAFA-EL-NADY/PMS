using PMS.Application.Common.Interfaces;

namespace PMS.Infrastructure.Services;

/// <summary>
/// Phase-0 tenant context: returns the seeded demo tenant so the catalog works before auth exists.
/// Replaced by a JWT-claim-based implementation in Phase 2.
/// </summary>
public class DevTenantContext : ITenantContext
{
    /// <summary>Fixed demo tenant id, also used by the seeder.</summary>
    public static readonly Guid DemoTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Guid TenantId => DemoTenantId;
}
