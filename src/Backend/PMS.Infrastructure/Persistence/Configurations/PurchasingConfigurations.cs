using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> b)
    {
        b.ToTable("Suppliers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.SupplierName);
        b.Property(x => x.ContactName).HasMaxLength(FieldLengths.ContactName);
        b.Property(x => x.Email).HasMaxLength(FieldLengths.Email);
        b.Property(x => x.Phone).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.Address).HasMaxLength(FieldLengths.Address);
        b.Property(x => x.Notes).HasMaxLength(FieldLengths.SupplierNotes);

        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);

        // Name-sorted list. Case-insensitive uniqueness is a raw-SQL index on lower("Name")
        // (migration AddPurchasing) — EF can't model expression indexes.
        b.HasIndex(x => new { x.TenantID, x.Name });
    }
}

public class SupplierItemCodeConfiguration : IEntityTypeConfiguration<SupplierItemCode>
{
    public void Configure(EntityTypeBuilder<SupplierItemCode> b)
    {
        b.ToTable("SupplierItemCodes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).IsRequired().HasMaxLength(FieldLengths.SupplierItemCode);

        // A learned code is a lookup aid, not a record: it goes with its supplier or item.
        b.HasOne(x => x.Supplier).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.SupplierId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // One item per code per supplier, case ignored: a raw-SQL unique index on
        // ("TenantID", "SupplierId", lower("Code")) (migration AddSupplierItemCodes) — EF can't
        // model expression indexes. Matching queries use Code.ToLower() so they hit it.
        b.HasIndex(x => new { x.TenantID, x.VariantId });
    }
}

public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> b)
    {
        b.ToTable("PurchaseOrders");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Notes).HasMaxLength(FieldLengths.PurchaseOrderNotes);
        b.Property(x => x.CloseReason).HasMaxLength(FieldLengths.CloseReason);
        b.Property(x => x.SupplierInvoiceNumber).HasMaxLength(FieldLengths.SupplierInvoiceNumber);
        b.Property(x => x.OrderedTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.ReceivedTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.PaidTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Ignore(x => x.IsEditable);
        b.Ignore(x => x.AmountToPay);
        b.Ignore(x => x.Remaining);
        b.Ignore(x => x.PaymentStatus);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_PurchaseOrders_OrderedTotal", "\"OrderedTotal\" >= 0");
            t.HasCheckConstraint("CK_PurchaseOrders_ReceivedTotal", "\"ReceivedTotal\" >= 0");
            t.HasCheckConstraint("CK_PurchaseOrders_PaidTotal", "\"PaidTotal\" >= 0");
        });

        // Restrict: purchase orders are financial records.
        b.HasOne(x => x.Supplier).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.SupplierId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreatedBy).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.CreatedByUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // PO numbers are sequential per tenant and never repeat (see ReceiptNumberAllocator).
        b.HasIndex(x => new { x.TenantID, x.PoNumber }).IsUnique();
        // List: newest first, optionally by status.
        b.HasIndex(x => new { x.TenantID, x.CreatedAt }).IsDescending(false, true);
        b.HasIndex(x => new { x.TenantID, x.Status, x.CreatedAt }).IsDescending(false, false, true);
        b.HasIndex(x => new { x.TenantID, x.SupplierId });
        // The same supplier invoice is never recorded twice.
        b.HasIndex(x => new { x.TenantID, x.SupplierId, x.SupplierInvoiceNumber }).IsUnique()
            .HasFilter("\"SupplierInvoiceNumber\" IS NOT NULL");
        b.HasIndex(x => new { x.TenantID, x.StoreId });
        b.HasIndex(x => new { x.TenantID, x.CreatedByUserId });

        // Serializes receipts against one order: the loser of a race gets 409.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

public class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> b)
    {
        b.ToTable("PurchaseOrderLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(FieldLengths.ProductName);
        b.Property(x => x.Sku).IsRequired().HasMaxLength(FieldLengths.Sku);
        b.Property(x => x.UnitCost).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);
        b.Ignore(x => x.Remaining);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_PurchaseOrderLines_QuantityOrdered", "\"QuantityOrdered\" > 0");
            t.HasCheckConstraint("CK_PurchaseOrderLines_QuantityReceived",
                "\"QuantityReceived\" >= 0 AND \"QuantityReceived\" <= \"QuantityOrdered\"");
            t.HasCheckConstraint("CK_PurchaseOrderLines_UnitCost", "\"UnitCost\" >= 0");
        });

        b.HasOne(x => x.PurchaseOrder).WithMany(o => o.Lines)
            .HasForeignKey(x => new { x.TenantID, x.PurchaseOrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // One line per variant on an order.
        b.HasIndex(x => new { x.TenantID, x.PurchaseOrderId, x.VariantId }).IsUnique();
        b.HasIndex(x => new { x.TenantID, x.VariantId });
    }
}

public class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> b)
    {
        b.ToTable("GoodsReceipts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Note).HasMaxLength(FieldLengths.ReceiptNote);
        b.Property(x => x.Total).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.ToTable(t => t.HasCheckConstraint("CK_GoodsReceipts_Total", "\"Total\" >= 0"));

        b.HasOne(x => x.PurchaseOrder).WithMany(o => o.Receipts)
            .HasForeignKey(x => new { x.TenantID, x.PurchaseOrderId })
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

        b.HasIndex(x => new { x.TenantID, x.PurchaseOrderId });
        b.HasIndex(x => new { x.TenantID, x.StoreId });
        b.HasIndex(x => new { x.TenantID, x.UserId });
    }
}

public class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> b)
    {
        b.ToTable("GoodsReceiptLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.UnitCost).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);
        b.Property(x => x.LineTotal).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_GoodsReceiptLines_Quantity", "\"Quantity\" > 0");
            t.HasCheckConstraint("CK_GoodsReceiptLines_UnitCost", "\"UnitCost\" >= 0");
            t.HasCheckConstraint("CK_GoodsReceiptLines_LineTotal", "\"LineTotal\" >= 0");
        });

        b.HasOne(x => x.GoodsReceipt).WithMany(r => r.Lines)
            .HasForeignKey(x => new { x.TenantID, x.GoodsReceiptId })
            .HasPrincipalKey(r => new { r.TenantID, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.PurchaseOrderLine).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.PurchaseOrderLineId })
            .HasPrincipalKey(l => new { l.TenantID, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantID, v.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.GoodsReceiptId });
        b.HasIndex(x => new { x.TenantID, x.PurchaseOrderLineId });
        b.HasIndex(x => new { x.TenantID, x.VariantId });
    }
}

public class PurchaseOrderPaymentConfiguration : IEntityTypeConfiguration<PurchaseOrderPayment>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderPayment> b)
    {
        b.ToTable("PurchaseOrderPayments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.Note).HasMaxLength(FieldLengths.PaymentNote);
        b.Ignore(x => x.IsRemoved);
        b.ToTable(t => t.HasCheckConstraint("CK_PurchaseOrderPayments_Amount", "\"Amount\" > 0"));

        // Restrict: payments are financial records.
        b.HasOne(x => x.PurchaseOrder).WithMany(o => o.Payments)
            .HasForeignKey(x => new { x.TenantID, x.PurchaseOrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.UserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RemovedBy).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.RemovedByUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.PurchaseOrderId });
        b.HasIndex(x => new { x.TenantID, x.UserId });
        b.HasIndex(x => new { x.TenantID, x.RemovedByUserId });
    }
}
