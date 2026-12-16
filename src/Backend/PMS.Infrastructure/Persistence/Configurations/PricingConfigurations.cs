using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

// Promotions and the discounts applied to sales. Composite (TenantID, Id) FKs like everywhere else.

public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> b)
    {
        b.ToTable("Promotions", t =>
        {
            t.HasCheckConstraint("CK_Promotions_Value", "\"Value\" >= 0");
            t.HasCheckConstraint("CK_Promotions_Period", "\"EndsAt\" IS NULL OR \"EndsAt\" > \"StartsAt\"");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.PromotionName);
        b.Property(x => x.Type).HasConversion<int>();
        b.Property(x => x.Scope).HasConversion<int>();
        b.Property(x => x.Value).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);

        // The POS loads the live ones (active, not yet ended); the list sorts by start.
        b.HasIndex(x => new { x.TenantID, x.IsActive, x.EndsAt });
        b.HasIndex(x => new { x.TenantID, x.StartsAt });
    }
}

public class PromotionTargetConfiguration : IEntityTypeConfiguration<PromotionTarget>
{
    public void Configure(EntityTypeBuilder<PromotionTarget> b)
    {
        b.ToTable("PromotionTargets", t => t.HasCheckConstraint(
            "CK_PromotionTargets_OneTarget", "(\"CategoryId\" IS NOT NULL) <> (\"ProductId\" IS NOT NULL)"));
        b.HasKey(x => x.Id);

        b.HasOne(x => x.Promotion).WithMany(p => p.Targets)
            .HasForeignKey(x => new { x.TenantID, x.PromotionId })
            .HasPrincipalKey(p => new { p.TenantID, p.Id })
            .OnDelete(DeleteBehavior.Cascade);
        // Optional composite FKs: the unused one is NULL, which Postgres doesn't check.
        b.HasOne(x => x.Category).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.CategoryId })
            .HasPrincipalKey(c => new { c.TenantID, c.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Product).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.ProductId })
            .HasPrincipalKey(p => new { p.TenantID, p.Id })
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.TenantID, x.PromotionId });
    }
}

public class SalesOrderDiscountConfiguration : IEntityTypeConfiguration<SalesOrderDiscount>
{
    public void Configure(EntityTypeBuilder<SalesOrderDiscount> b)
    {
        b.ToTable("SalesOrderDiscounts", t => t.HasCheckConstraint("CK_SalesOrderDiscounts_Amount", "\"Amount\" >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Source).HasConversion<int>();
        b.Property(x => x.Kind).HasConversion<int>();
        b.Property(x => x.Name).HasMaxLength(FieldLengths.PromotionName);
        b.Property(x => x.Reason).HasMaxLength(FieldLengths.DiscountReason);
        b.Property(x => x.Value).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale);
        b.Property(x => x.Amount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);

        b.HasOne(x => x.Order).WithMany(o => o.Discounts)
            .HasForeignKey(x => new { x.TenantID, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Line).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.LineId })
            .HasPrincipalKey(l => new { l.TenantID, l.Id })
            .OnDelete(DeleteBehavior.Cascade);
        // Restrict: promotions are switched off, never deleted, so the sales that used them keep the link.
        b.HasOne(x => x.Promotion).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.PromotionId })
            .HasPrincipalKey(p => new { p.TenantID, p.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.OrderId });
        b.HasIndex(x => new { x.TenantID, x.LineId });
        // "Times used" on the promotions screen.
        b.HasIndex(x => new { x.TenantID, x.PromotionId });
    }
}
