using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.Infrastructure.Services;

namespace PMS.Infrastructure.Persistence;

/// <summary>
/// Seeds the demo tenant + store, an admin user, and ports the legacy StaticDataService catalog
/// (categories, attributes, products, primary variants, attribute values) so the UI stays populated.
/// Demo admin login: admin@pms.com / Admin@123
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db, IPasswordHasher passwordHasher, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);

        if (await db.Tenants.AnyAsync(t => t.Id == DevTenantContext.DemoTenantId, ct))
            return;

        var tenant = new Tenant
        {
            Id = DevTenantContext.DemoTenantId,
            Name = "Demo Retailer",
            Slug = "demo",
            CurrencyCode = "USD",
            ContactEmail = "admin@pms.com",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Tenants.Add(tenant);

        var store = new Store { TenantID = tenant.Id, Name = "Downtown", IsActive = true };
        db.Stores.Add(store);
        // Second location enables stock transfers in the demo.
        db.Stores.Add(new Store { TenantID = tenant.Id, Name = "Warehouse", IsActive = true, IsWarehouse = true });

        // Roles + demo admin user (login: admin@pms.com / Admin@123).
        var adminRole = new Role { TenantID = tenant.Id, Name = "Admin" };
        db.Roles.Add(adminRole);
        db.Roles.Add(new Role { TenantID = tenant.Id, Name = "Manager" });
        db.Roles.Add(new Role { TenantID = tenant.Id, Name = "Cashier" });
        db.Users.Add(new User
        {
            TenantID = tenant.Id,
            StoreId = store.Id,
            RoleId = adminRole.Id,
            Username = "Admin User",
            Email = "admin@pms.com",
            PasswordHash = passwordHasher.Hash("Admin@123"),
            IsActive = true
        });

        // Categories + attributes (mirrors StaticDataService.productCategories).
        var categoryDefs = new (string Name, (string Key, string Label)[] Attrs)[]
        {
            ("Tops",        new[] { ("size","Size"), ("color","Color"), ("brand","Brand") }),
            ("Bottoms",     new[] { ("size","Size"), ("fit","Fit"), ("brand","Brand") }),
            ("Shoes",       new[] { ("size","Size"), ("color","Color"), ("brand","Brand") }),
            ("Accessories", new[] { ("material","Material"), ("brand","Brand") }),
            ("Dresses",     new[] { ("size","Size"), ("color","Color"), ("pattern","Pattern") }),
            ("Outerwear",   new[] { ("size","Size"), ("material","Material"), ("brand","Brand") }),
            ("Activewear",  new[] { ("size","Size"), ("activity","Activity"), ("brand","Brand") }),
            ("Electronics", new[] { ("type","Type"), ("voltage","Voltage"), ("brand","Brand") }),
        };

        var categories = new Dictionary<string, Category>();
        var attributes = new Dictionary<(string Cat, string Key), ProductAttribute>();
        foreach (var def in categoryDefs)
        {
            var category = new Category { TenantID = tenant.Id, Name = def.Name };
            foreach (var (key, label) in def.Attrs)
            {
                var attr = new ProductAttribute { TenantID = tenant.Id, Key = key, Label = label };
                category.Attributes.Add(attr);
                attributes[(def.Name, key)] = attr;
            }
            categories[def.Name] = category;
            db.Categories.Add(category);
        }

        // Products + primary variants + attribute values (mirrors StaticDataService.products).
        var productDefs = new (string Name, string Sku, string Cat, decimal Price, decimal Cost, string Status, string Barcode, (string Key, string Val)[] Attrs)[]
        {
            ("Classic White T-Shirt","TSH-CLS-001","Tops",45,15,"active","8901234560011", new[]{("size","M"),("color","White"),("brand","Urban Basic")}),
            ("Slim Fit Jeans","JNS-SLM-004","Bottoms",60,22,"active","8901234560028", new[]{("size","32"),("fit","Slim"),("brand","Denim Co")}),
            ("Leather Belt","BLT-LTH-012","Accessories",25,8,"active","8901234560035", new[]{("material","Leather"),("brand","Craft Line")}),
            ("Running Sneakers","SNK-RUN-007","Shoes",80,28,"active","8901234560042", new[]{("size","42"),("color","Black"),("brand","SprintX")}),
            ("Summer Floral Dress","DRS-SMR-008","Dresses",75,25,"active","8901234560059", new[]{("size","S"),("color","Blue"),("pattern","Floral")}),
            ("Zip-Up Hoodie","HDY-ZIP-002","Outerwear",55,18,"active","8901234560066", new[]{("size","L"),("material","Cotton Blend"),("brand","North Street")}),
            ("Cargo Shorts","SRT-CRG-003","Bottoms",40,12,"active","8901234560073", new[]{("size","34"),("fit","Relaxed"),("brand","Field Fit")}),
            ("Canvas Tote Bag","BAG-CVS-009","Accessories",30,7,"active","8901234560080", new[]{("material","Canvas"),("brand","Carry Co")}),
            ("Denim Jacket","JKT-DNM-005","Outerwear",90,32,"active","8901234560097", new[]{("size","M"),("material","Denim"),("brand","StoneWash")}),
            ("Yoga Leggings","LGG-YGA-011","Activewear",50,16,"active","8901234560103", new[]{("size","S"),("activity","Yoga"),("brand","FlowFit")}),
            ("Polo Shirt Navy","PLO-NVY-006","Tops",48,16,"active","8901234560110", new[]{("size","L"),("color","Navy"),("brand","Classic Line")}),
            ("Canvas Sneakers","SNK-CVS-015","Shoes",70,24,"active","8901234560127", new[]{("size","41"),("color","White"),("brand","StreetGo")}),
            ("Linen Blazer","BLZ-LNN-013","Outerwear",120,45,"draft","8901234560134", new[]{("size","M"),("material","Linen"),("brand","Refined Co")}),
            ("Silk Scarf","SCF-SLK-014","Accessories",35,10,"active","8901234560141", new[]{("material","Silk"),("brand","Luxe Craft")}),
        };

        // On-hand quantities per SKU (mirrors the legacy mock stock levels).
        var onHandBySku = new Dictionary<string, int>
        {
            ["TSH-CLS-001"] = 124,
            ["JNS-SLM-004"] = 88,
            ["BLT-LTH-012"] = 45,
            ["SNK-RUN-007"] = 4,
            ["DRS-SMR-008"] = 32,
            ["HDY-ZIP-002"] = 67,
            ["SRT-CRG-003"] = 3,
            ["BAG-CVS-009"] = 0,
            ["JKT-DNM-005"] = 21,
            ["LGG-YGA-011"] = 55,
            ["PLO-NVY-006"] = 0,
            ["SNK-CVS-015"] = 19,
            ["BLZ-LNN-013"] = 12,
            ["SCF-SLK-014"] = 28,
        };

        var valueCache = new Dictionary<(ProductAttribute, string), ProductAttributeValue>();
        foreach (var p in productDefs)
        {
            var category = categories[p.Cat];
            var product = new Product
            {
                TenantID = tenant.Id,
                Name = p.Name,
                Category = category,
                BasePrice = p.Price,
                BaseCost = p.Cost,
                Status = p.Status == "draft" ? ProductStatus.Draft : ProductStatus.Active,
                IsActive = true
            };

            var variant = new ProductVariant
            {
                TenantID = tenant.Id,
                Product = product,
                Sku = p.Sku,
                Barcode = p.Barcode,
                SellingPrice = p.Price,
                CostPrice = p.Cost,
                IsPrimary = true,
                IsActive = true
            };
            product.Variants.Add(variant);

            foreach (var (key, val) in p.Attrs)
            {
                if (!attributes.TryGetValue((p.Cat, key), out var attr)) continue;
                if (!valueCache.TryGetValue((attr, val), out var attrValue))
                {
                    attrValue = new ProductAttributeValue { TenantID = tenant.Id, ValueName = val };
                    attr.Values.Add(attrValue);
                    valueCache[(attr, val)] = attrValue;
                }
                variant.AttributeMap.Add(new VariantAttributeMap { TenantID = tenant.Id, Value = attrValue });
            }

            db.Products.Add(product);

            db.InventoryStock.Add(new InventoryStock
            {
                TenantID = tenant.Id,
                Variant = variant,
                StoreId = store.Id,
                QuantityOnHand = onHandBySku.TryGetValue(p.Sku, out var qty) ? qty : 25,
                Reserved = 0,
                ReorderPoint = 15
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
