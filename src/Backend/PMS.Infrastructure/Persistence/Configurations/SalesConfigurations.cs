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
        b.Property(x => x.RefundedTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.PaidTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.BalanceDue).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Ignore(x => x.PaymentStatus);
        b.ToTable(t => t.HasCheckConstraint("CK_SalesOrders_Balance",
            "\"PaidTotal\" >= 0 AND \"BalanceDue\" >= 0 AND \"BalanceDue\" <= \"TotalAmount\""));
        // xmin: two tills voiding (or returning against) the same sale at once — one wins, the
        // other gets 409, so stock is never restored twice and a line is never over-returned.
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
        b.HasOne(x => x.ReviewedBy).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.ReviewedByUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        // SaleReviewReasons codes, as a Postgres text[].
        b.Property(x => x.ReviewReasons).HasDefaultValueSql("'{}'::text[]");
        // Optional (NULL CustomerId skips the check); customers are deactivated, never deleted.
        b.HasOne(x => x.Customer).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.CustomerId })
            .HasPrincipalKey(c => new { c.TenantID, c.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // Receipt numbers are sequential per store and never repeat (see ReceiptNumberAllocator).
        b.HasIndex(x => new { x.TenantID, x.StoreId, x.ReceiptNumber }).IsUnique();
        // Sales history: newest first, for all stores or one store (also serves the Store FK).
        b.HasIndex(x => new { x.TenantID, x.TransactionDateTime }).IsDescending(false, true);
        b.HasIndex(x => new { x.TenantID, x.StoreId, x.TransactionDateTime }).IsDescending(false, false, true);
        // A customer's purchase history, newest first (also serves the Customer FK).
        b.HasIndex(x => new { x.TenantID, x.CustomerId, x.TransactionDateTime }).IsDescending(false, false, true);
        // Sales still owing (the Sales page's "partially paid" filter): few rows, so a partial index.
        b.HasIndex(x => new { x.TenantID, x.TransactionDateTime }, "IX_SalesOrders_TenantID_BalanceDue_Open")
            .IsDescending(false, true)
            .HasFilter("\"BalanceDue\" > 0");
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
        b.Property(x => x.UnitCost).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);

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
        b.Property(x => x.PointValue).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);
        b.ToTable(t => t.HasCheckConstraint("CK_Payments_Points", "(\"Points\" IS NULL) = (\"PointValue\" IS NULL) AND (\"Points\" IS NULL OR \"Points\" > 0)"));

        b.HasOne(x => x.Order).WithMany(o => o.Payments)
            .HasForeignKey(x => new { x.TenantID, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ReceivedBy).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.ReceivedByUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.OrderId });
        // Cashier report: money taken per user in a period.
        b.HasIndex(x => new { x.TenantID, x.ReceivedByUserId, x.PaidAt });
    }
}

public class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> b)
    {
        b.ToTable("Returns");
        b.HasKey(x => x.Id);
        b.Property(x => x.Reason).HasConversion<int>();
        b.Property(x => x.RefundMethod).HasConversion<int>();
        b.Property(x => x.Note).HasMaxLength(FieldLengths.ReturnNote);
        b.Property(x => x.RefundTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.PointsRefundValue).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.CreditedToBalance).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Ignore(x => x.CashRefund);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Returns_RefundTotal", "\"RefundTotal\" >= 0");
            t.HasCheckConstraint("CK_Returns_PointsRefund", "\"PointsRefunded\" >= 0 AND \"PointsRefundValue\" >= 0 AND \"CreditedToBalance\" >= 0 AND \"PointsRefundValue\" + \"CreditedToBalance\" <= \"RefundTotal\"");
        });

        // Restrict: returns are financial records, like the sales they belong to.
        b.HasOne(x => x.OriginalOrder).WithMany(o => o.Returns)
            .HasForeignKey(x => new { x.TenantID, x.OriginalOrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.UserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // Return numbers are sequential per store and never repeat (see ReceiptNumberAllocator).
        b.HasIndex(x => new { x.TenantID, x.StoreId, x.ReturnNumber }).IsUnique();
        b.HasIndex(x => new { x.TenantID, x.OriginalOrderId });
        // Returns list: newest first.
        b.HasIndex(x => new { x.TenantID, x.ReturnDateTime }).IsDescending(false, true);
        b.HasIndex(x => new { x.TenantID, x.UserId });
    }
}

public class SalesReturnLineConfiguration : IEntityTypeConfiguration<SalesReturnLine>
{
    public void Configure(EntityTypeBuilder<SalesReturnLine> b)
    {
        b.ToTable("ReturnLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Condition).HasConversion<int>();
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(FieldLengths.ProductName);
        b.Property(x => x.Sku).IsRequired().HasMaxLength(FieldLengths.Sku);
        b.Property(x => x.RefundAmount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ReturnLines_Quantity", "\"Quantity\" > 0");
            t.HasCheckConstraint("CK_ReturnLines_RefundAmount", "\"RefundAmount\" >= 0");
        });

        b.HasOne(x => x.Return).WithMany(r => r.Lines)
            .HasForeignKey(x => new { x.TenantID, x.ReturnId })
            .HasPrincipalKey(r => new { r.TenantID, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.OriginalLine).WithMany(l => l.ReturnLines)
            .HasForeignKey(x => new { x.TenantID, x.OriginalLineId })
            .HasPrincipalKey(l => new { l.TenantID, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.ReturnId });
        b.HasIndex(x => new { x.TenantID, x.OriginalLineId });
        b.HasIndex(x => new { x.TenantID, x.VariantId });
    }
}

public class ReceiptSettingsConfiguration : IEntityTypeConfiguration<ReceiptSettings>
{
    public void Configure(EntityTypeBuilder<ReceiptSettings> b)
    {
        b.ToTable("ReceiptSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.HeaderNote).HasMaxLength(FieldLengths.ReceiptHeaderNote);
        b.Property(x => x.FooterMessage).HasMaxLength(FieldLengths.ReceiptFooterMessage);

        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);
        // One set per tenant.
        b.HasIndex(x => x.TenantID).IsUnique();
    }
}

public class PosSettingsConfiguration : IEntityTypeConfiguration<PosSettings>
{
    public void Configure(EntityTypeBuilder<PosSettings> b)
    {
        b.ToTable("PosSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.MaxManualDiscountPercent).HasPrecision(DecimalPrecision.RateDigits, DecimalPrecision.RateScale)
            .HasDefaultValue(PosSettings.DefaultMaxManualDiscountPercent);
        b.ToTable(t => t.HasCheckConstraint("CK_PosSettings_MaxManualDiscount",
            "\"MaxManualDiscountPercent\" > 0 AND \"MaxManualDiscountPercent\" < 100"));

        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);
        // One set of rules per tenant.
        b.HasIndex(x => x.TenantID).IsUnique();
    }
}
