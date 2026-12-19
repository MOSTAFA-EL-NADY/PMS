using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.UnitTests.Security;

/// <summary>The role decisions approved on Dec 18 2026 (docs/rbac-plan), checked key by key.</summary>
public class DefaultRolePermissionsTests
{
    [Fact]
    public void Admin_HasEveryPermission() => Assert.Equal(P.All.Order(), DefaultRolePermissions.Admin.Order());

    [Fact]
    public void EveryDefault_IsAKnownKey_WithNoDuplicates()
    {
        foreach (var set in new[] { DefaultRolePermissions.Admin, DefaultRolePermissions.Manager, DefaultRolePermissions.Cashier })
        {
            Assert.All(set, key => Assert.True(P.IsKnown(key), key));
            Assert.Equal(set.Count, set.Distinct().Count());
        }
        Assert.Equal(P.All.Count, P.All.Distinct().Count());
    }

    [Theory]
    // Decision 10: profit and supplier payments are the owner's.
    [InlineData(P.Finance.ReportsProfit)]
    [InlineData(P.Purchasing.Pay)]
    [InlineData(P.Finance.ExpensesManage)]
    [InlineData(P.Admin.StoresManage)]
    [InlineData(P.Admin.SettingsManage)]
    public void Manager_DoesNotGetOwnerOnlyPermissions(string key)
        => Assert.DoesNotContain(key, DefaultRolePermissions.Manager);

    [Theory]
    [InlineData(P.Sales.Void)]
    [InlineData(P.Sales.ViewAll)]
    [InlineData(P.Catalog.CostView)]           // decision 3: no cost for cashiers
    [InlineData(P.Pos.DiscountUnlimited)]      // decision 4: manual discount only up to the limit
    [InlineData(P.Catalog.Manage)]
    [InlineData(P.Inventory.Adjust)]
    [InlineData(P.Purchasing.Receive)]
    [InlineData(P.Finance.ReportsSales)]
    [InlineData(P.Admin.UsersManage)]
    public void Cashier_DoesNotGet(string key) => Assert.DoesNotContain(key, DefaultRolePermissions.Cashier);

    [Theory]
    [InlineData(P.Pos.Sell)]
    [InlineData(P.Pos.DiscountManual)]         // decision 4
    [InlineData(P.Returns.Create)]             // decision 5 (changed Dec 18): cashiers can return
    [InlineData(P.Customers.Manage)]
    [InlineData(P.Inventory.View)]
    public void Cashier_Gets(string key) => Assert.Contains(key, DefaultRolePermissions.Cashier);

    [Fact]
    public void Cashier_IsASubsetOfManager_AndManagerOfAdmin()
    {
        Assert.Subset(DefaultRolePermissions.Manager.ToHashSet(), DefaultRolePermissions.Cashier.ToHashSet());
        Assert.Subset(DefaultRolePermissions.Admin.ToHashSet(), DefaultRolePermissions.Manager.ToHashSet());
    }

    [Fact]
    public void CreateSystemRoles_GivesEachRoleItsDefaults_ForTheTenant()
    {
        var tenantId = Guid.NewGuid();

        var roles = DefaultRolePermissions.CreateSystemRoles(tenantId);

        Assert.Equal(RoleCodes.System, roles.Select(r => r.Code));
        Assert.All(roles, r =>
        {
            Assert.True(r.IsSystem);
            Assert.Equal(tenantId, r.TenantID);
            Assert.Equal(DefaultRolePermissions.For(r.Code).Order(), r.Permissions.Select(p => p.PermissionKey).Order());
            Assert.All(r.Permissions, p => Assert.Equal(tenantId, p.TenantID));
        });
    }

    /// <summary>
    /// Products, purchase orders and the profit reports show cost to whoever may open them. That is
    /// only right while every role allowed in also holds catalog.cost.view, so this fails the day a
    /// role (e.g. from a future role editor) gets one without the other.
    /// </summary>
    [Fact]
    public void EveryRoleThatOpensCostScreens_MaySeeCost()
    {
        var costScreens = new[] { P.Catalog.Manage, P.Catalog.PricingManage, P.Purchasing.Manage, P.Purchasing.Receive, P.Finance.ReportsProfit };
        foreach (var set in new[] { DefaultRolePermissions.Admin, DefaultRolePermissions.Manager, DefaultRolePermissions.Cashier })
            if (costScreens.Any(set.Contains))
                Assert.Contains(P.Catalog.CostView, set);
    }
}
