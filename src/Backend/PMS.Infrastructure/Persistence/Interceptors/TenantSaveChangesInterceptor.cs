using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Stamps TenantID on inserted ITenantScoped entities (from the current tenant context) and
/// maintains CreatedAt/UpdatedAt audit timestamps.
///
/// Fails closed: a row is never written without a tenant, a signed-in request never writes another
/// tenant's row, and a row never moves between tenants. Anonymous flows (registration, seeding)
/// have no tenant context and must set TenantID themselves.
///
/// Also stamps <see cref="ProductVariant.PriceChangedAt"/> / <see cref="ProductVariant.PreviousSellingPrice"/>
/// whenever a variant's selling price really changes, whichever handler changed it.
/// </summary>
public class TenantSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ITenantContext _tenantContext;

    public TenantSaveChangesInterceptor(ITenantContext tenantContext) => _tenantContext = tenantContext;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null) return;
        var now = DateTime.UtcNow;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is ITenantScoped scoped)
                GuardTenant(entry, scoped, _tenantContext.TenantId);

            if (entry.Entity is AuditableEntity auditable)
            {
                if (entry.State == EntityState.Added && auditable.CreatedAt == default)
                    auditable.CreatedAt = now;
                if (entry.State == EntityState.Modified)
                    auditable.UpdatedAt = now;
            }

            if (entry.Entity is ProductVariant variant && entry.State == EntityState.Modified)
                StampPriceChange(entry, variant, now);
        }
    }

    /// <summary>A saved variant whose selling price differs from the one loaded: record when, and the old price.</summary>
    private static void StampPriceChange(EntityEntry entry, ProductVariant variant, DateTime now)
    {
        var before = (decimal)entry.Property(nameof(ProductVariant.SellingPrice)).OriginalValue!;
        if (before == variant.SellingPrice) return;
        variant.PreviousSellingPrice = before;
        variant.PriceChangedAt = now;
    }

    private static void GuardTenant(EntityEntry entry, ITenantScoped scoped, Guid currentTenant)
    {
        var name = entry.Metadata.ClrType.Name;
        switch (entry.State)
        {
            case EntityState.Added when scoped.TenantID == Guid.Empty:
                if (currentTenant == Guid.Empty)
                    throw new InvalidOperationException($"Refusing to insert {name} without a tenant (no tenant context and no TenantID set).");
                scoped.TenantID = currentTenant;
                break;
            case EntityState.Added when currentTenant != Guid.Empty && scoped.TenantID != currentTenant:
                throw new InvalidOperationException($"Refusing to insert {name} for another tenant.");
            // EF already refuses this where (TenantID, Id) is an alternate key; this covers the
            // tables no composite FK points at. Compare values, not IsModified: Update() on a
            // detached entity flags every column modified.
            case EntityState.Modified when !Equals(
                entry.Property(nameof(ITenantScoped.TenantID)).OriginalValue,
                entry.Property(nameof(ITenantScoped.TenantID)).CurrentValue):
                throw new InvalidOperationException($"Refusing to move {name} to another tenant.");
        }
    }
}
