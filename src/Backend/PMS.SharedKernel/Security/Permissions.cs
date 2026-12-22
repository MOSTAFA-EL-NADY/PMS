namespace PMS.SharedKernel.Security;

/// <summary>
/// Every permission key the API checks. A role is a set of these keys (<c>RolePermissions</c>);
/// a request declares the key(s) it needs with <c>[RequiresPermission]</c>. The keys are a public
/// contract: they are stored in the database, sent to the frontend (<c>/api/auth/me</c>) and
/// translated there under <c>permissions.*</c>. Rename one only together with a data migration.
/// </summary>
public static class Permissions
{
    public static class Pos
    {
        /// <summary>Open the POS and sell (online checkout and offline sync).</summary>
        public const string Sell = "pos.sell";
        /// <summary>Manual discount on a line or the whole sale, up to the configured limit.</summary>
        public const string DiscountManual = "pos.discount.manual";
        /// <summary>Manual discount with no limit (still never 100%).</summary>
        public const string DiscountUnlimited = "pos.discount.unlimited";
    }

    public static class Sales
    {
        /// <summary>See every cashier's sales; without it a user sees only their own.</summary>
        public const string ViewAll = "sales.view.all";
        public const string Void = "sales.void";
        /// <summary>Take the rest of a sale paid in part (marks it paid in full).</summary>
        public const string Collect = "sales.collect";
    }

    public static class Returns
    {
        /// <summary>Return items from a sold receipt.</summary>
        public const string Create = "returns.create";
    }

    public static class Customers
    {
        public const string Manage = "customers.manage";
        /// <summary>Add or remove a customer's loyalty points by hand.</summary>
        public const string LoyaltyAdjust = "loyalty.adjust";
    }

    public static class Catalog
    {
        /// <summary>Products, categories, attributes, media and barcodes.</summary>
        public const string Manage = "catalog.manage";
        /// <summary>See cost and margin on any screen.</summary>
        public const string CostView = "catalog.cost.view";
        /// <summary>Promotions and scheduled discounts.</summary>
        public const string PricingManage = "pricing.manage";
    }

    public static class Inventory
    {
        public const string View = "inventory.view";
        /// <summary>Adjust quantities and reorder points.</summary>
        public const string Adjust = "inventory.adjust";
        public const string Transfer = "inventory.transfer";
    }

    public static class Purchasing
    {
        /// <summary>Purchase orders, purchase invoices and suppliers.</summary>
        public const string Manage = "purchasing.manage";
        /// <summary>Receive goods (moves stock and cost).</summary>
        public const string Receive = "purchasing.receive";
        /// <summary>Record and remove supplier payments.</summary>
        public const string Pay = "purchasing.pay";
    }

    public static class Finance
    {
        public const string ExpensesManage = "expenses.manage";
        /// <summary>Sales reports and the dashboard.</summary>
        public const string ReportsSales = "reports.sales";
        /// <summary>Profit, cost, stock value and supplier reports.</summary>
        public const string ReportsProfit = "reports.profit";
    }

    public static class Admin
    {
        public const string StoresManage = "stores.manage";
        /// <summary>Taxes, loyalty and the other tenant settings.</summary>
        public const string SettingsManage = "settings.manage";
        public const string UsersManage = "users.manage";
        /// <summary>Desktop edition: backups and restore, the license and the support logs.</summary>
        public const string SystemManage = "system.manage";
    }

    /// <summary>Every key above, in a stable order.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Pos.Sell, Pos.DiscountManual, Pos.DiscountUnlimited,
        Sales.ViewAll, Sales.Void, Sales.Collect,
        Returns.Create,
        Customers.Manage, Customers.LoyaltyAdjust,
        Catalog.Manage, Catalog.CostView, Catalog.PricingManage,
        Inventory.View, Inventory.Adjust, Inventory.Transfer,
        Purchasing.Manage, Purchasing.Receive, Purchasing.Pay,
        Finance.ExpensesManage, Finance.ReportsSales, Finance.ReportsProfit,
        Admin.StoresManage, Admin.SettingsManage, Admin.UsersManage, Admin.SystemManage,
    ];

    public static bool IsKnown(string key) => All.Contains(key);
}
