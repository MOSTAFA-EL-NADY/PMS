using PMS.Application.Common.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Infrastructure.Persistence.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.ToTable("Roles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.RoleName);
        b.Property(x => x.Code).IsRequired().HasMaxLength(FieldLengths.RoleCode);
        b.HasIndex(x => new { x.TenantID, x.Name }).IsUnique();
        b.HasIndex(x => new { x.TenantID, x.Code }).IsUnique();
    }
}

public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.ToTable("RolePermissions");
        // One row per (role, key); TenantID leads so the composite FK below is the key's prefix.
        b.HasKey(x => new { x.TenantID, x.RoleId, x.PermissionKey });
        b.Property(x => x.PermissionKey).IsRequired().HasMaxLength(FieldLengths.PermissionKey);

        // Composite FK with TenantID: a role can never be granted from another tenant's row.
        b.HasOne(x => x.Role).WithMany(r => r.Permissions)
            .HasForeignKey(x => new { x.TenantID, x.RoleId })
            .HasPrincipalKey(r => new { r.TenantID, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.HasKey(x => x.Id);
        b.Property(x => x.Username).IsRequired().HasMaxLength(FieldLengths.Username);
        b.Property(x => x.Email).IsRequired().HasMaxLength(FieldLengths.Email);
        b.Property(x => x.PasswordHash).IsRequired().HasMaxLength(FieldLengths.PasswordHash);
        b.Property(x => x.PreferredLanguage).IsRequired().HasMaxLength(FieldLengths.LanguageCode).HasDefaultValue(SupportedLanguages.Default);
        b.Property(x => x.MustChangePassword).HasDefaultValue(false);
        b.Property(x => x.SessionVersion).HasDefaultValue(0);

        b.HasOne(x => x.Role).WithMany(r => r.Users)
            .HasForeignKey(x => new { x.TenantID, x.RoleId })
            .HasPrincipalKey(r => new { r.TenantID, r.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict, not SetNull: the FK now includes the non-nullable TenantID, and ON DELETE SET
        // NULL would try to null every column in it. Stores are deactivated rather than deleted
        // (see UpdateStoreCommandHandler), so nothing relies on the old null-out behaviour.
        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);

        // One account per email across every organization: signing in finds the account by email
        // alone (filter bypassed at login). Emails are stored normalized (UserEmails.Normalize).
        b.HasIndex(x => x.Email).IsUnique();
    }
}

public class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> b)
    {
        b.ToTable("PasswordResetTokens");
        b.HasKey(x => x.Id);
        b.Property(x => x.TokenHash).IsRequired().HasMaxLength(FieldLengths.TokenHash);
        // xmin: two resets with the same link at once — one wins, the other gets 409.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        b.HasOne(x => x.User).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.UserId })
            .HasPrincipalKey(u => new { u.TenantID, u.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // A link is found by its hash alone (no tenant yet), so the hash is unique everywhere.
        b.HasIndex(x => x.TokenHash).IsUnique();
        // "How many links did this user ask for in the last hour" (also serves the User FK).
        b.HasIndex(x => new { x.TenantID, x.UserId, x.CreatedAt });
    }
}
