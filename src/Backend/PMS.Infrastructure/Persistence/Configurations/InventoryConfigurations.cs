using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Entities;
using PMS.Domain.Common;

namespace PMS.Infrastructure.Persistence.Configurations;

public class InventoryStockConfiguration : IEntityTypeConfiguration<InventoryStock>
{
    public void Configure(EntityTypeBuilder<InventoryStock> b)
    {
        b.ToTable("InventoryStock");
        b.HasKey(x => x.Id);

        b.HasOne(x => x.Variant).WithMany(v => v.Stocks)
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // One stock row per variant/store, per tenant.
        b.HasIndex(x => new { x.TenantID, x.VariantId, x.StoreId }).IsUnique();

        // PostgreSQL optimistic concurrency via the system xmin column
        // (equivalent to UseXminAsConcurrencyToken(); written explicitly for API stability).
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

public class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> b)
    {
        b.ToTable("StockTransfers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Notes).HasMaxLength(FieldLengths.TransferNotes);
        b.HasOne(x => x.SourceStore).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.SourceStoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DestinationStore).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.DestinationStoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantID, x.TransferDate });
    }
}

public class StockTransferLineConfiguration : IEntityTypeConfiguration<StockTransferLine>
{
    public void Configure(EntityTypeBuilder<StockTransferLine> b)
    {
        b.ToTable("StockTransferLines");
        b.HasKey(x => x.Id);
        b.HasOne(x => x.Transfer).WithMany(t => t.Lines)
            .HasForeignKey(x => new { x.TenantID, x.TransferId })
            .HasPrincipalKey(t => new { t.TenantID, t.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class InventoryAuditLogConfiguration : IEntityTypeConfiguration<InventoryAuditLog>
{
    public void Configure(EntityTypeBuilder<InventoryAuditLog> b)
    {
        b.ToTable("InventoryAuditLog");
        b.HasKey(x => x.Id);
        b.Property(x => x.TransactionType).HasConversion<int>();
        b.Property(x => x.ReferenceType).HasMaxLength(FieldLengths.AuditReferenceType);
        b.Property(x => x.Reason).HasMaxLength(FieldLengths.AuditReason);
        b.HasIndex(x => new { x.TenantID, x.ReferenceType, x.ReferenceId });
        b.HasIndex(x => new { x.TenantID, x.VariantId, x.StoreId });
    }
}
