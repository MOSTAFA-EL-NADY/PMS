using PMS.SharedKernel.Security;

namespace PMS.Application.Common.Security;

/// <summary>
/// A cashier sells at one branch only: the one on their user record (decision 2,
/// docs/rbac-plan.md). Managers and owners may sell at every branch, whatever branch their record names.
/// </summary>
public static class StoreBinding
{
    /// <summary>The branch a user with <paramref name="roleCode"/> and home branch <paramref name="storeId"/> is tied to; null for every branch.</summary>
    public static Guid? BoundStore(string roleCode, Guid? storeId)
        => roleCode == RoleCodes.Cashier ? storeId : null;

    /// <summary>Whether a user tied to <paramref name="boundStoreId"/> may sell at <paramref name="storeId"/>.</summary>
    public static bool MaySellAt(Guid? boundStoreId, Guid storeId)
        => boundStoreId is not { } bound || bound == storeId;
}
