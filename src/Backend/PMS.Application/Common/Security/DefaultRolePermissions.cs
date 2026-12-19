using PMS.Domain.Entities;
using PMS.SharedKernel.Security;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Common.Security;

/// <summary>
/// The permissions each system role starts with (docs/rbac-plan decisions, Dec 18 2026). Used when
/// a tenant registers and by the demo seeder; the migration that introduced RBAC wrote the same
/// sets for tenants that already existed. Roles are fixed for now, so this is the whole matrix.
/// </summary>
public static class DefaultRolePermissions
{
    /// <summary>The owner: everything.</summary>
    public static readonly IReadOnlyList<string> Admin = P.All;

    /// <summary>Runs the shop day to day. No profit, expenses, supplier payments, stores or settings.</summary>
    public static readonly IReadOnlyList<string> Manager =
    [
        P.Pos.Sell, P.Pos.DiscountManual, P.Pos.DiscountUnlimited,
        P.Sales.ViewAll, P.Sales.Void, P.Sales.Collect,
        P.Returns.Create,
        P.Customers.Manage, P.Customers.LoyaltyAdjust,
        P.Catalog.Manage, P.Catalog.CostView, P.Catalog.PricingManage,
        P.Inventory.View, P.Inventory.Adjust, P.Inventory.Transfer,
        P.Purchasing.Manage, P.Purchasing.Receive,
        P.Finance.ReportsSales,
        // Cashiers only; the users phase enforces that a manager can't create or promote above cashier.
        P.Admin.UsersManage,
    ];

    /// <summary>Sells, collects what customers owe, returns, adds customers at the till and looks at stock. No cost, no voids.</summary>
    public static readonly IReadOnlyList<string> Cashier =
    [
        P.Pos.Sell, P.Pos.DiscountManual,
        // Taking the rest of a sale paid in part is taking money, like selling (at their own branch only).
        P.Sales.Collect,
        P.Returns.Create,
        P.Customers.Manage,
        P.Inventory.View,
    ];

    /// <summary>The default set of a system role code, or empty for any other role.</summary>
    public static IReadOnlyList<string> For(string roleCode) => roleCode switch
    {
        RoleCodes.Admin => Admin,
        RoleCodes.Manager => Manager,
        RoleCodes.Cashier => Cashier,
        _ => [],
    };

    /// <summary>
    /// The Admin, Manager and Cashier roles of a new tenant, each with its default permissions.
    /// Admin is first. The caller adds them to the context (one SaveChanges with the tenant).
    /// </summary>
    public static IReadOnlyList<Role> CreateSystemRoles(Guid tenantId) => RoleCodes.System
        .Select(code => new Role
        {
            TenantID = tenantId,
            Name = code,
            Code = code,
            IsSystem = true,
            Permissions = For(code).Select(key => new RolePermission { TenantID = tenantId, PermissionKey = key }).ToList(),
        })
        .ToList();
}
