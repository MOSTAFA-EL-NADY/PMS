using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Security;

namespace PMS.Admin.Api.IntegrationTests;

/// <summary>A shop made straight in the database (the admin API never registers one): owner, cashier, branches, products.</summary>
public sealed record SeededShop(Guid TenantId, string Name, Guid OwnerId, string OwnerEmail, Guid CashierId, string CashierEmail);

public static class ShopSeed
{
    public static async Task<SeededShop> ShopAsync(this AdminApiFactory factory, string name, int branches = 1, int products = 0,
        DateTime? createdAt = null)
    {
        SeededShop? shop = null;
        await factory.WithDbAsync(async db =>
        {
            var tag = Guid.NewGuid().ToString("N")[..10];
            var tenant = new Tenant { Name = name, Slug = $"shop-{tag}", CurrencyCode = "EGP" };
            if (createdAt is { } at) tenant.CreatedAt = at;
            var admin = new Role { TenantID = tenant.Id, Name = RoleCodes.Admin, Code = RoleCodes.Admin, IsSystem = true };
            var cashierRole = new Role { TenantID = tenant.Id, Name = RoleCodes.Cashier, Code = RoleCodes.Cashier, IsSystem = true };
            var stores = Enumerable.Range(1, branches).Select(i => new Store { TenantID = tenant.Id, Name = $"فرع {i}" }).ToList();
            var owner = new User { TenantID = tenant.Id, RoleId = admin.Id, Username = "صاحب المحل", Email = $"owner-{tag}@shop.test", PasswordHash = "x" };
            var cashier = new User
            {
                TenantID = tenant.Id, RoleId = cashierRole.Id, StoreId = stores[0].Id, Username = "كاشير",
                Email = $"cashier-{tag}@shop.test", PasswordHash = "x", LastLoginAt = new DateTime(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc),
            };
            db.AddRange(tenant, admin, cashierRole, owner, cashier);
            db.AddRange(stores);
            if (products > 0)
            {
                var category = new Category { TenantID = tenant.Id, Name = "ملابس" };
                db.Add(category);
                db.AddRange(Enumerable.Range(1, products).Select(i => new Product { TenantID = tenant.Id, Name = $"منتج {i}", CategoryId = category.Id }));
            }
            await db.SaveChangesAsync();
            shop = new SeededShop(tenant.Id, name, owner.Id, owner.Email, cashier.Id, cashier.Email);
        });
        return shop!;
    }
}
