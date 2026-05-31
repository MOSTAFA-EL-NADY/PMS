using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Stamps TenantID on inserted ITenantScoped entities (from the current tenant context) and
/// maintains CreatedAt/UpdatedAt audit timestamps.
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
            if (entry.Entity is ITenantScoped scoped && entry.State == EntityState.Added && scoped.TenantID == Guid.Empty)
                scoped.TenantID = _tenantContext.TenantId;

            if (entry.Entity is AuditableEntity auditable)
            {
                if (entry.State == EntityState.Added && auditable.CreatedAt == default)
                    auditable.CreatedAt = now;
                if (entry.State == EntityState.Modified)
                    auditable.UpdatedAt = now;
            }
        }
    }
}
