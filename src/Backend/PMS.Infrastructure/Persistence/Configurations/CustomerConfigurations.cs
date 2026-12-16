using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

// Customers & loyalty. FKs are composite (TenantID, Id) like everywhere else — see the header in
// CatalogConfigurations.cs.

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("Customers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.CustomerName);
        b.Property(x => x.Phone).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.PhoneDigits).HasMaxLength(FieldLengths.Phone);
        b.Property(x => x.Email).HasMaxLength(FieldLengths.Email);
        b.Property(x => x.Notes).HasMaxLength(FieldLengths.CustomerNotes);

        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);

        // Name-sorted list. One customer per phone (digits) per tenant. Case-insensitive email
        // uniqueness and the trigram search indexes are raw SQL in migration AddCustomersAndLoyalty
        // (EF can't model expression indexes).
        b.HasIndex(x => new { x.TenantID, x.Name });
        b.HasIndex(x => new { x.TenantID, x.PhoneDigits }).IsUnique().HasFilter("\"PhoneDigits\" IS NOT NULL");
    }
}

public class LoyaltyTransactionConfiguration : IEntityTypeConfiguration<LoyaltyTransaction>
{
    public void Configure(EntityTypeBuilder<LoyaltyTransaction> b)
    {
        b.ToTable("LoyaltyTransactions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<int>();
        b.Property(x => x.Note).HasMaxLength(FieldLengths.LoyaltyNote);
        b.ToTable(t => t.HasCheckConstraint("CK_LoyaltyTransactions_Points", "\"Points\" <> 0"));

        // Restrict throughout: the ledger is history, like the sales it refers to.
        b.HasOne(x => x.Customer).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.CustomerId })
            .HasPrincipalKey(c => new { c.TenantID, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.SalesOrder).WithMany(o => o.LoyaltyTransactions)
            .HasForeignKey(x => new { x.TenantID, x.SalesOrderId })
            .HasPrincipalKey(o => new { o.TenantID, o.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.SalesReturn).WithMany(r => r.LoyaltyTransactions)
            .HasForeignKey(x => new { x.TenantID, x.SalesReturnId })
            .HasPrincipalKey(r => new { r.TenantID, r.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.UserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // A customer's history, newest first; what a sale or a return earned / took back.
        b.HasIndex(x => new { x.TenantID, x.CustomerId, x.CreatedAt }).IsDescending(false, false, true);
        b.HasIndex(x => new { x.TenantID, x.SalesOrderId });
        b.HasIndex(x => new { x.TenantID, x.SalesReturnId });
        b.HasIndex(x => new { x.TenantID, x.UserId });
    }
}

public class LoyaltySettingsConfiguration : IEntityTypeConfiguration<LoyaltySettings>
{
    public void Configure(EntityTypeBuilder<LoyaltySettings> b)
    {
        b.ToTable("LoyaltySettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.AmountPerPoint).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.PointValue).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale)
            .HasDefaultValue(LoyaltySettings.DefaultPointValue);
        b.Property(x => x.MinRedeemPoints).HasDefaultValue(LoyaltySettings.DefaultMinRedeemPoints);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_LoyaltySettings_Redemption", "\"PointValue\" > 0 AND \"MinRedeemPoints\" > 0");
            t.HasCheckConstraint("CK_LoyaltySettings_AmountPerPoint", "\"AmountPerPoint\" > 0");
            t.HasCheckConstraint("CK_LoyaltySettings_Thresholds",
                "\"SilverThreshold\" > 0 AND \"SilverThreshold\" < \"GoldThreshold\" AND \"GoldThreshold\" < \"PlatinumThreshold\"");
        });

        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);
        // One set of rules per tenant.
        b.HasIndex(x => x.TenantID).IsUnique();
    }
}
