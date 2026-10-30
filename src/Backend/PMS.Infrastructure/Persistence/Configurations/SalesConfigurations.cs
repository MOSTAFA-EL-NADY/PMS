using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Entities;
using PMS.Domain.Common;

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
        b.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.TaxRateName);
        b.Property(x => x.RatePercent).HasPrecision(DecimalPrecision.RateDigits, DecimalPrecision.RateScale);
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
        b.Property(x => x.SubTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.DiscountTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.TaxTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.TotalAmount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.VoidReason).HasMaxLength(FieldLengths.VoidReason);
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

        // Receipt numbers are sequential per store and never repeat (see ReceiptNumberAllocator).
        b.HasIndex(x => new { x.TenantID, x.StoreId, x.ReceiptNumber }).IsUnique();
        // Sales history: newest first, for all stores or one store (also serves the Store FK).
        b.HasIndex(x => new { x.TenantID, x.TransactionDateTime }).IsDescending(false, true);
        b.HasIndex(x => new { x.TenantID, x.StoreId, x.TransactionDateTime }).IsDescending(false, false, true);
        b.HasIndex(x => new { x.TenantID, x.CustomerId });
    }
}

public class SalesOrderLineConfiguration : IEntityTypeConfiguration<SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SalesOrderLine> b)
    {
        b.ToTable("SalesOrderLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(FieldLengths.ProductName);
        b.Property(x => x.Sku).IsRequired().HasMaxLength(FieldLengths.Sku);
        b.Property(x => x.UnitPrice).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);
        b.Property(x => x.LineDiscount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.TaxRatePercent).HasPrecision(DecimalPrecision.RateDigits, DecimalPrecision.RateScale);
        b.Property(x => x.TaxAmount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.LineTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);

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
        b.Property(x => x.Amount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.TenderedAmount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.Reference).HasMaxLength(FieldLengths.PaymentReference);

        b.HasOne(x => x.Order).WithMany(o => o.Payments)
            .HasForeignKey(x => new { x.TenantID, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.TenantID, x.OrderId });
    }
}
