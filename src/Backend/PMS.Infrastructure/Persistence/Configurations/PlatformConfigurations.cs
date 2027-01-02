using PMS.Application.Common.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// The platform admin's tables (PMS.Admin.Api). Not tenant-scoped: no TenantID, no query filter.
/// The shops API's database login has no rights on them but <c>PlatformAdmins.Email</c>
/// (scripts/db/roles.sql), which the one-email-one-account check reads.
/// </summary>
public class PlatformAdminConfiguration : IEntityTypeConfiguration<PlatformAdmin>
{
    public void Configure(EntityTypeBuilder<PlatformAdmin> b)
    {
        b.ToTable("PlatformAdmins");
        b.HasKey(x => x.Id);
        b.Property(x => x.Email).IsRequired().HasMaxLength(FieldLengths.Email);
        b.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.AdminName);
        b.Property(x => x.PasswordHash).IsRequired().HasMaxLength(FieldLengths.PasswordHash);
        b.Property(x => x.TotpSecret).HasMaxLength(FieldLengths.ProtectedSecret);
        b.Property(x => x.PendingTotpSecret).HasMaxLength(FieldLengths.ProtectedSecret);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.SessionVersion).HasDefaultValue(0);
        b.Property(x => x.FailedSignIns).HasDefaultValue(0);
        b.Ignore(x => x.TotpEnabled);
        // Stored normalized (UserEmails.Normalize), like Users.Email.
        b.HasIndex(x => x.Email).IsUnique();
        // Two admins changing the same account at the same moment: the second gets 409.
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

public class PlatformAuditEntryConfiguration : IEntityTypeConfiguration<PlatformAuditEntry>
{
    public void Configure(EntityTypeBuilder<PlatformAuditEntry> b)
    {
        b.ToTable("PlatformAuditLog");
        b.HasKey(x => x.Id);
        b.Property(x => x.Action).IsRequired().HasMaxLength(FieldLengths.AuditAction);
        b.Property(x => x.Details).HasMaxLength(FieldLengths.AuditDetails);
        b.Property(x => x.IpAddress).HasMaxLength(FieldLengths.IpAddress);
        // No FK to PlatformAdmins or Tenants: the log outlives what it talks about.
        b.HasIndex(x => x.CreatedAt).IsDescending();
        b.HasIndex(x => new { x.TenantId, x.CreatedAt }).IsDescending(false, true);
    }
}

public class PlatformTenantNoteConfiguration : IEntityTypeConfiguration<PlatformTenantNote>
{
    public void Configure(EntityTypeBuilder<PlatformTenantNote> b)
    {
        b.ToTable("PlatformTenantNotes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Text).IsRequired().HasMaxLength(FieldLengths.AdminNote);
        // A shop or an admin with notes is never deleted (neither is deleted today).
        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Admin).WithMany().HasForeignKey(x => x.AdminId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.CreatedAt }).IsDescending(false, true);
    }
}

public class PlatformNoticeConfiguration : IEntityTypeConfiguration<PlatformNotice>
{
    public void Configure(EntityTypeBuilder<PlatformNotice> b)
    {
        b.ToTable("PlatformNotices");
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).IsRequired().HasMaxLength(FieldLengths.NoticeKind);
        b.Property(x => x.Key).IsRequired().HasMaxLength(FieldLengths.NoticeKey);
        // Sent once: the row goes in before the email does.
        b.HasIndex(x => new { x.Kind, x.Key }).IsUnique();
    }
}
