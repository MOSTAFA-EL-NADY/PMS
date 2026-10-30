using System.Reflection;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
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
    public DbSet<User> Users => Set<User>();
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // pg_trgm: trigram GIN indexes for substring search; btree_gin: lets those indexes lead
        // with TenantID, so a search only visits the current tenant's rows.
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasPostgresExtension("btree_gin");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Global tenant isolation filters (every ITenantScoped entity).
        modelBuilder.Entity<Store>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<Role>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<User>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<InventoryStock>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<InventoryAuditLog>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<StockTransfer>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<StockTransferLine>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<Category>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<ProductAttribute>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<ProductAttributeValue>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<Product>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<ProductVariant>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<VariantAttributeMap>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<ProductMedia>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<TaxRate>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<SalesOrder>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<SalesOrderLine>().HasQueryFilter(e => e.TenantID == CurrentTenantId);
        modelBuilder.Entity<Payment>().HasQueryFilter(e => e.TenantID == CurrentTenantId);

        base.OnModelCreating(modelBuilder);
    }
}
