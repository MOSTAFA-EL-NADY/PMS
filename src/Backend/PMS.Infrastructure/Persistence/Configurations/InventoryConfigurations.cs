using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

public class InventoryStockConfiguration : IEntityTypeConfiguration<InventoryStock>
{
    public void Configure(EntityTypeBuilder<InventoryStock> b)
    {
        b.ToTable("InventoryStock");
        b.HasKey(x => x.Id);

        b.HasOne(x => x.Variant).WithMany(v => v.Stocks).HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Store).WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Cascade);

        // One stock row per variant/store, per tenant.
        b.HasIndex(x => new { x.TenantID, x.VariantId, x.StoreId }).IsUnique();

        // PostgreSQL optimistic concurrency via the system xmin column
        // (equivalent to UseXminAsConcurrencyToken(); written explicitly for API stability).
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

public class InventoryAuditLogConfiguration : IEntityTypeConfiguration<InventoryAuditLog>
{
    public void Configure(EntityTypeBuilder<InventoryAuditLog> b)
    {
        b.ToTable("InventoryAuditLog");
        b.HasKey(x => x.Id);
        b.Property(x => x.TransactionType).HasConversion<int>();
        b.Property(x => x.ReferenceType).HasMaxLength(50);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantID, x.ReferenceType, x.ReferenceId });
        b.HasIndex(x => new { x.TenantID, x.VariantId, x.StoreId });
    }
}
