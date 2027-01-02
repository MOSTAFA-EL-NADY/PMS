using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Subscriptions (web edition). <c>Plans</c> and <c>PlatformSettings</c> are platform-wide (no
/// TenantID, no filter); <c>TenantSubscriptions</c> is tenant-scoped, one row per tenant. The shops'
/// database login can read them and make a shop's trial at registration, never change them
/// (scripts/db/roles.sql).
/// </summary>
public class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> b)
    {
        b.ToTable("Plans");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).IsRequired().HasMaxLength(FieldLengths.PlanCode);
        b.Property(x => x.NameAr).IsRequired().HasMaxLength(FieldLengths.PlanName);
        b.Property(x => x.NameEn).IsRequired().HasMaxLength(FieldLengths.PlanName);
        b.Property(x => x.PriceMonthly).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.PriceYearly).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(FieldLengths.CurrencyCode);
        b.HasIndex(x => x.Code).IsUnique();
        // Two admins saving the same plan at the same moment: the second gets 409.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

public class PlatformSettingsConfiguration : IEntityTypeConfiguration<PlatformSettings>
{
    public void Configure(EntityTypeBuilder<PlatformSettings> b)
    {
        b.ToTable("PlatformSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.InstaPayAccount).HasMaxLength(FieldLengths.PaymentAccount);
        b.Property(x => x.VodafoneCashNumber).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.PaymentAccountName).HasMaxLength(FieldLengths.PaymentAccountName);
        b.Property(x => x.SupportPhone).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.SupportWhatsApp).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.SupportEmail).HasMaxLength(FieldLengths.Email);
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

public class TenantSubscriptionConfiguration : IEntityTypeConfiguration<TenantSubscription>
{
    public void Configure(EntityTypeBuilder<TenantSubscription> b)
    {
        b.ToTable("TenantSubscriptions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).IsRequired().HasMaxLength(FieldLengths.SubscriptionCode);
        b.Property(x => x.BillingCycle).IsRequired().HasMaxLength(FieldLengths.SubscriptionCode);
        b.HasOne(x => x.Tenant).WithOne(t => t.Subscription).HasForeignKey<TenantSubscription>(x => x.TenantID)
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
        // One subscription per shop.
        b.HasIndex(x => x.TenantID).IsUnique();
        // An admin change at the same moment as another: the second gets 409.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

/// <summary>
/// Payments a shop reports (or an admin records). Partial unique indexes keep the rules even when two
/// requests race: one pending payment per shop, one live (not rejected) payment per method and
/// reference across every shop, one row per reporting screen's id.
/// </summary>
public class SubscriptionPaymentConfiguration : IEntityTypeConfiguration<SubscriptionPayment>
{
    public void Configure(EntityTypeBuilder<SubscriptionPayment> b)
    {
        b.ToTable("SubscriptionPayments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(FieldLengths.CurrencyCode);
        b.Property(x => x.Method).IsRequired().HasMaxLength(FieldLengths.SubscriptionCode);
        b.Property(x => x.Reference).IsRequired().HasMaxLength(FieldLengths.PaymentReference);
        b.Property(x => x.PayerNumber).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.Cycle).IsRequired().HasMaxLength(FieldLengths.SubscriptionCode);
        b.Property(x => x.Status).IsRequired().HasMaxLength(FieldLengths.SubscriptionCode);
        b.Property(x => x.RejectReason).HasMaxLength(FieldLengths.PaymentNote);

        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);
        // Restrict: users are turned off, never deleted.
        b.HasOne(x => x.ReportedBy).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.ReportedByUserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.ClientRequestId }).IsUnique().HasFilter("\"ClientRequestId\" IS NOT NULL");
        b.HasIndex(x => new { x.Method, x.Reference }).IsUnique().HasFilter("\"Status\" <> 'rejected'");
        b.HasIndex(x => x.TenantID).IsUnique().HasFilter("\"Status\" = 'pending'")
            .HasDatabaseName("IX_SubscriptionPayments_TenantID_Pending");
        b.HasIndex(x => new { x.TenantID, x.CreatedAt });
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        // Two admins deciding the same payment at the same moment: the second is refused.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}
