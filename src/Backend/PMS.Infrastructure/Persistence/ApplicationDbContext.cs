using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    /// <summary>Current tenant id, used by entity configurations to build global query filters.</summary>
    public Guid CurrentTenantId => _tenantContext.TenantId;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    // The platform admin (PMS.Admin.Api). Not tenant-scoped.
    public DbSet<PlatformAdmin> PlatformAdmins => Set<PlatformAdmin>();
    public DbSet<PlatformAuditEntry> PlatformAuditLog => Set<PlatformAuditEntry>();
    public DbSet<PlatformTenantNote> PlatformTenantNotes => Set<PlatformTenantNote>();
    // Subscriptions (web edition). Plans and PlatformSettings are platform-wide; TenantSubscriptions is tenant-scoped.
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<PlatformSettings> PlatformSettings => Set<PlatformSettings>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();
    public DbSet<PlatformNotice> PlatformNotices => Set<PlatformNotice>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductAttribute> ProductAttributes => Set<ProductAttribute>();
    public DbSet<ProductAttributeValue> ProductAttributeValues => Set<ProductAttributeValue>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<VariantAttributeMap> VariantAttributeMaps => Set<VariantAttributeMap>();
    public DbSet<ProductMedia> ProductMedia => Set<ProductMedia>();
    public DbSet<InventoryStock> InventoryStock => Set<InventoryStock>();
    public DbSet<InventoryAuditLog> InventoryAuditLogs => Set<InventoryAuditLog>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<TaxRate> TaxRates => Set<TaxRate>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderLine> SalesOrderLines => Set<SalesOrderLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<SalesReturn> Returns => Set<SalesReturn>();
    public DbSet<SalesReturnLine> ReturnLines => Set<SalesReturnLine>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierItemCode> SupplierItemCodes => Set<SupplierItemCode>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<PurchaseOrderPayment> PurchaseOrderPayments => Set<PurchaseOrderPayment>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();
    public DbSet<LoyaltySettings> LoyaltySettings => Set<LoyaltySettings>();
    public DbSet<PosSettings> PosSettings => Set<PosSettings>();
    public DbSet<ReceiptSettings> ReceiptSettings => Set<ReceiptSettings>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<PromotionTarget> PromotionTargets => Set<PromotionTarget>();
    public DbSet<SalesOrderDiscount> SalesOrderDiscounts => Set<SalesOrderDiscount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // pg_trgm: trigram GIN indexes for substring search; btree_gin: lets those indexes lead
        // with TenantID, so a search only visits the current tenant's rows.
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasPostgresExtension("btree_gin");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        RegisterReportFunctions(modelBuilder);

        // Tenant isolation: EVERY ITenantScoped entity gets `TenantID == CurrentTenantId`, found by
        // reflection so a new entity can't be forgotten. The filter reads CurrentTenantId off this
        // context instance, so EF parameterizes it per query rather than baking in one tenant.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(e => typeof(ITenantScoped).IsAssignableFrom(e.ClrType) && e.BaseType is null))
        {
            var entity = Expression.Parameter(entityType.ClrType, "e");
            var filter = Expression.Lambda(
                Expression.Equal(
                    Expression.Property(entity, nameof(ITenantScoped.TenantID)),
                    Expression.Property(Expression.Constant(this), nameof(CurrentTenantId))),
                entity);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
        }

        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// <see cref="ReportDbFunctions.LocalDate"/> → <c>CAST(timezone(tz, instant) AS date)</c>:
    /// timezone() turns a timestamptz into the wall-clock time of an IANA zone.
    /// </summary>
    private static void RegisterReportFunctions(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDbFunction(typeof(ReportDbFunctions).GetMethod(nameof(ReportDbFunctions.LocalDate))!)
            .HasTranslation(args => new SqlUnaryExpression(
                ExpressionType.Convert,
                new SqlFunctionExpression(
                    "timezone", [args[1], args[0]], nullable: true, argumentsPropagateNullability: [true, true],
                    typeof(DateTime), typeMapping: null),
                typeof(DateOnly), typeMapping: null));
    }
}
