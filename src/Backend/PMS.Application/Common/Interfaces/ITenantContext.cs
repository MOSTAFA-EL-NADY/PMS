namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Resolves the current tenant for the request. Phase 0 uses a dev-default tenant;
/// Phase 2 swaps in a JWT-claim-based implementation.
/// </summary>
public interface ITenantContext
{
    Guid TenantId { get; }
}
