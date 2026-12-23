using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Organization.Common;

/// <summary>
/// Branch names are how staff pick a branch in every dropdown, so they are unique per tenant
/// ignoring case: checked here, and backed by the unique index on (TenantID, lower(Name)).
/// </summary>
public static class StoreNames
{
    public static async Task EnsureFreeAsync(this IGenericRepository<Store> stores, string name, Guid? exceptId, CancellationToken ct)
    {
        if (await stores.Query().AnyAsync(s => s.Name.ToLower() == name.ToLower() && s.Id != exceptId, ct))
            throw new BusinessRuleException(ErrorCodes.Store.NameTaken,
                $"A store named '{name}' already exists.", ("name", name));
    }
}
