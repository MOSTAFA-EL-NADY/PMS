using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.UnitTests.Security;

/// <summary>
/// The reviewed contract of who may send what, request by request, with the default roles
/// (A = Admin, M = Manager, C = Cashier). It is written out by hand on purpose: changing a
/// request's [RequiresPermission] or a role's defaults changes this table too, in the same diff.
/// A new request must be added here, so nobody adds an endpoint without deciding who gets it.
/// </summary>
public class RequestAccessMatrixTests
{
    private const string Anonymous = "anonymous";

    private static readonly Dictionary<string, string> Expected = new()
    {
        ["LoginCommand"] = "anonymous",
        ["RegisterTenantCommand"] = "anonymous",
        ["ForgotPasswordCommand"] = "anonymous",
        ["ResetPasswordCommand"] = "anonymous",
        // Desktop edition (one shop, one PC): before sign-in the app asks the setup state; a new PC
        // restores the shop at setup; the owner sets a new password with the recovery key.
        ["GetDesktopStatusQuery"] = "anonymous",
        ["RestoreAtSetupCommand"] = "anonymous",
        ["RecoverPasswordCommand"] = "anonymous",
        // Backups, restore, license and support logs: the owner only.
        ["CreateBackupCommand"] = "A",
        ["GetBackupsQuery"] = "A",
        ["RestoreBackupCommand"] = "A",
        ["RestoreUploadedBackupCommand"] = "A",
        ["GetBackupSettingsQuery"] = "A",
        ["UpdateBackupSettingsCommand"] = "A",
        ["GetRecoveryKeyQuery"] = "A",
        ["GetLicenseStatusQuery"] = "A",
        ["ActivateLicenseCommand"] = "A",
        ["ExportLogsQuery"] = "A",
        ["GetCurrentUserQuery"] = "AMC",
        ["GetMySubscriptionQuery"] = "AMC",
        ["GetMySubscriptionPaymentsQuery"] = "A",
        ["ReportSubscriptionPaymentCommand"] = "A",
        ["GetSupportInfoQuery"] = "anonymous",
        ["GetPublicPlansQuery"] = "anonymous",
        ["UpdateMyPreferencesCommand"] = "AMC",
        ["ChangeMyPasswordCommand"] = "AMC",
        // Users: a manager manages cashiers only (checked in the handlers).
        ["GetUsersQuery"] = "AM",
        ["CreateUserCommand"] = "AM",
        ["UpdateUserCommand"] = "AM",
        ["SetUserActiveCommand"] = "AM",
        ["ResetUserPasswordCommand"] = "AM",
        ["GetRolesQuery"] = "AM",
        ["GetStoresQuery"] = "AMC",
        ["GetStoreTotalsQuery"] = "A",
        ["CreateStoreCommand"] = "A",
        ["UpdateStoreCommand"] = "A",
        ["GetGeneralSettingsQuery"] = "AMC",
        ["SetTenantTimeZoneCommand"] = "A",
        ["UpdateBusinessProfileCommand"] = "A",
        ["GetReceiptSettingsQuery"] = "AMC",
        ["UpdateReceiptSettingsCommand"] = "A",
        ["GetCategoriesQuery"] = "AMC",
        ["CreateCategoryCommand"] = "AM",
        ["AddAttributeCommand"] = "AM",
        ["DeleteCategoryCommand"] = "AM",
        ["RemoveAttributeCommand"] = "AM",
        ["GetProductsQuery"] = "AM",
        ["GetProductsBulkQuery"] = "AM",
        ["GetLabelSummaryQuery"] = "AM",
        ["GetBelowCostCountQuery"] = "AM",
        ["GetProductByIdQuery"] = "AM",
        ["GetProductMediaQuery"] = "AM",
        ["CreateProductCommand"] = "AM",
        ["GenerateInternalBarcodeCommand"] = "AM",
        ["UpdateProductCommand"] = "AM",
        ["DeleteProductCommand"] = "AM",
        ["UploadProductMediaCommand"] = "AM",
        ["SetPrimaryProductMediaCommand"] = "AM",
        ["DeleteProductMediaCommand"] = "AM",
        ["GetMediaFileQuery"] = "AMC",
        ["ScanPosItemQuery"] = "AMC",
        ["SearchPosItemsQuery"] = "AMC",
        ["GetPosItemsSnapshotQuery"] = "AMC",
        ["CheckoutCommand"] = "AMC",
        ["SyncOfflineSalesCommand"] = "AMC",
        // Browser errors: anyone signed in (limited per user by the API).
        ["ReportClientErrorsCommand"] = "AMC",
        ["GetSalesOrdersQuery"] = "AMC",
        ["GetSalesOrderQuery"] = "AMC",
        ["VoidSaleCommand"] = "AM",
        ["GetDefaultTaxRateQuery"] = "AMC",
        ["SetDefaultTaxRateCommand"] = "A",
        ["GetPosSettingsQuery"] = "AMC",
        ["UpdatePosSettingsCommand"] = "A",
        ["UpdatePaymentMethodsCommand"] = "A",
        ["MarkSaleReviewedCommand"] = "AM",
        // Taking what a customer still owes is taking money, like selling: cashiers too (own branch, checked in the handler).
        ["CollectSaleBalanceCommand"] = "AMC",
        ["CreateReturnCommand"] = "AMC",
        ["GetReturnsQuery"] = "AMC",
        ["GetReturnQuery"] = "AMC",
        ["GetReturnTotalsQuery"] = "AMC",
        ["GetCustomersQuery"] = "AMC",
        ["GetCustomerQuery"] = "AMC",
        ["GetCustomerTotalsQuery"] = "AMC",
        ["CreateCustomerCommand"] = "AMC",
        ["UpdateCustomerCommand"] = "AMC",
        ["SetCustomerActiveCommand"] = "AMC",
        ["GetLoyaltyLedgerQuery"] = "AMC",
        ["AdjustLoyaltyPointsCommand"] = "AM",
        ["GetLoyaltySettingsQuery"] = "AMC",
        ["UpdateLoyaltySettingsCommand"] = "A",
        ["GetPromotionsQuery"] = "AM",
        ["GetPromotionQuery"] = "AM",
        ["GetPromotionTotalsQuery"] = "AM",
        ["CreatePromotionCommand"] = "AM",
        ["UpdatePromotionCommand"] = "AM",
        ["SetPromotionActiveCommand"] = "AM",
        ["GetPosPromotionsQuery"] = "AMC",
        ["GetInventoryQuery"] = "AMC",
        ["GetInventoryOverviewQuery"] = "AMC",
        ["GetStockTransfersQuery"] = "AMC",
        ["GetStockableVariantsQuery"] = "AM",
        ["AdjustStockCommand"] = "AM",
        ["SetReorderPointCommand"] = "AM",
        ["CreateStockTransferCommand"] = "AM",
        ["GetPurchaseOrdersQuery"] = "AM",
        ["GetPurchaseOrderQuery"] = "AM",
        ["GetPurchaseOrderTotalsQuery"] = "AM",
        ["GetPurchasableVariantsQuery"] = "AM",
        ["LookupPurchasableVariantQuery"] = "AM",
        ["MatchInvoiceImportQuery"] = "AM",
        ["CreatePurchaseOrderCommand"] = "AM",
        ["UpdatePurchaseOrderCommand"] = "AM",
        ["SubmitPurchaseOrderCommand"] = "AM",
        ["CancelPurchaseOrderCommand"] = "AM",
        ["ClosePurchaseOrderCommand"] = "AM",
        ["ReceivePurchaseOrderCommand"] = "AM",
        ["RecordPurchaseInvoiceCommand"] = "AM",
        ["RecordPurchasePaymentCommand"] = "A",
        ["RemovePurchasePaymentCommand"] = "A",
        ["GetSuppliersQuery"] = "AM",
        ["GetSupplierQuery"] = "AM",
        ["CreateSupplierCommand"] = "AM",
        ["UpdateSupplierCommand"] = "AM",
        ["SetSupplierActiveCommand"] = "AM",
        ["GetExpensesQuery"] = "A",
        ["GetExpenseTotalsQuery"] = "A",
        ["GetExpenseCategoriesQuery"] = "A",
        ["CreateExpenseCommand"] = "A",
        ["UpdateExpenseCommand"] = "A",
        ["DeleteExpenseCommand"] = "A",
        ["GetRecurringExpensesQuery"] = "A",
        ["CreateRecurringExpenseCommand"] = "A",
        ["UpdateRecurringExpenseCommand"] = "A",
        ["SetRecurringExpenseActiveCommand"] = "A",
        ["DeleteRecurringExpenseCommand"] = "A",
        ["GenerateDueExpensesCommand"] = "A",
        ["GetSalesSummaryQuery"] = "AM",
        ["GetSalesTrendQuery"] = "AM",
        ["GetCategorySalesQuery"] = "AM",
        ["GetStoreSalesQuery"] = "AM",
        ["GetCashierReportQuery"] = "AMC",
        ["GetCashierReportTotalsQuery"] = "AMC",
        ["GetProductPerformanceQuery"] = "AM",
        ["GetSlowMoversQuery"] = "AM",
        ["GetSlowMoversBulkQuery"] = "AM",
        ["GetProfitReportQuery"] = "A",
        ["GetCostChangesQuery"] = "A",
        ["GetInventoryValuationQuery"] = "A",
        ["GetInventoryValuationBulkQuery"] = "A",
        ["GetInventoryValuationTotalsQuery"] = "A",
        ["GetSupplierReportQuery"] = "A",
        ["GetSupplierReportTotalsQuery"] = "A",
        ["GetSupplierAgingQuery"] = "A",
    };

    private static readonly Dictionary<char, IReadOnlySet<string>> Roles = new()
    {
        ['A'] = DefaultRolePermissions.Admin.ToHashSet(),
        ['M'] = DefaultRolePermissions.Manager.ToHashSet(),
        ['C'] = DefaultRolePermissions.Cashier.ToHashSet(),
    };

    private static readonly Type[] Requests = typeof(DefaultRolePermissions).Assembly.GetTypes()
        .Where(t => t is { IsAbstract: false, IsInterface: false }
                    && t.GetInterfaces().Any(i => i == typeof(IRequest)
                        || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))))
        .ToArray();

    public static TheoryData<string> RequestNames()
    {
        var data = new TheoryData<string>();
        foreach (var t in Requests.OrderBy(t => t.Name)) data.Add(t.Name);
        return data;
    }

    [Fact]
    public void TheTable_ListsEveryRequest_AndNothingElse()
    {
        var actual = Requests.Select(t => t.Name).ToHashSet();

        Assert.Empty(actual.Except(Expected.Keys).Order());
        Assert.Empty(Expected.Keys.Except(actual).Order());
    }

    [Theory]
    [MemberData(nameof(RequestNames))]
    public void EachRequest_IsOpenToExactlyTheExpectedRoles(string requestName)
    {
        var access = RequestAccess.For(Requests.Single(t => t.Name == requestName));

        var who = access.Anonymous
            ? Anonymous
            : string.Concat("AMC".Where(role => access.Allows(Roles[role])));

        Assert.Equal(Expected[requestName], who);
    }
}
