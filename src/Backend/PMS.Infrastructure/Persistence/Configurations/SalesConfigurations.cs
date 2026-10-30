using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

// Sales/POS tables. FKs are composite (TenantID, Id) like everywhere else — see the header in
// CatalogConfigurations.cs. Money: unit prices and rates keep 4 decimals (as variant prices do);
// line and order totals are rounded amounts at 2 decimals.

public class TaxRateConfiguration : IEntityTypeConfiguration<TaxRate>
{
    public void Configure(EntityTypeBuilder<TaxRate> b)
    {
        b.ToTable("TaxRates");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(100);
        b.Property(x => x.RatePercent).HasPrecision(7, 4);
        b.HasIndex(x => new { x.TenantID, x.Name }).IsUnique();
        // One default rate per tenant.
        b.HasIndex(x => x.TenantID).IsUnique().HasFilter("\"IsDefault\"");
    }
}

public class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    public void Configure(EntityTypeBuilder<SalesOrder> b)
    {
        b.ToTable("SalesOrders");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.SubTotal).HasPrecision(18, 2);
        b.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        b.Property(x => x.TaxTotal).HasPrecision(18, 2);
        b.Property(x => x.TotalAmount).HasPrecision(18, 2);
        b.Property(x => x.VoidReason).HasMaxLength(200);
        // xmin: two tills voiding the same sale at once — one wins, the other gets 409, so stock
        // is never restored twice.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        // Restrict: sales are financial records — stores/users are deactivated, never deleted.
        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Cashier).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.CashierUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.VoidedBy).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VoidedByUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.TransactionDateTime });
        b.HasIndex(x => new { x.TenantID, x.StoreId });
        b.HasIndex(x => new { x.TenantID, x.CustomerId });
    }
}

public class SalesOrderLineConfiguration : IEntityTypeConfiguration<SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SalesOrderLine> b)
    {
        b.ToTable("SalesOrderLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(200);
        b.Property(x => x.Sku).IsRequired().HasMaxLength(64);
        b.Property(x => x.UnitPrice).HasPrecision(18, 4);
        b.Property(x => x.LineDiscount).HasPrecision(18, 2);
        b.Property(x => x.TaxRatePercent).HasPrecision(7, 4);
        b.Property(x => x.TaxAmount).HasPrecision(18, 2);
        b.Property(x => x.LineTotal).HasPrecision(18, 2);

        b.HasOne(x => x.Order).WithMany(o => o.Lines)
            .HasForeignKey(x => new { x.TenantID, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        // Optional: TaxRateId is nullable, and PostgreSQL skips a composite FK check when any
        // column is NULL, so untaxed lines need no rate row.
        b.HasOne(x => x.TaxRate).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.TaxRateId })
            .HasPrincipalKey(t => new { t.TenantID, t.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.OrderId });
        b.HasIndex(x => new { x.TenantID, x.VariantId });
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Method).HasConversion<int>();
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.TenderedAmount).HasPrecision(18, 2);
        b.Property(x => x.Reference).HasMaxLength(100);

        b.HasOne(x => x.Order).WithMany(o => o.Payments)
            .HasForeignKey(x => new { x.TenantID, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.TenantID, x.OrderId });
    }
}
