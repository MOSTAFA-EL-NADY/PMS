using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> b)
    {
        b.ToTable("Tenants");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(200);
        b.Property(x => x.Slug).IsRequired().HasMaxLength(100);
        b.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        b.Property(x => x.ContactEmail).HasMaxLength(256);
        b.Property(x => x.ContactPhone).HasMaxLength(40);
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

public class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> b)
    {
        b.ToTable("Stores");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(200);
        b.Property(x => x.Address).HasMaxLength(500);
        b.HasOne(x => x.Tenant).WithMany(t => t.Stores).HasForeignKey(x => x.TenantID).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.TenantID);
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(100);
        b.HasOne(x => x.ParentCategory).WithMany().HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantID, x.Name }).IsUnique();
    }
}

public class ProductAttributeConfiguration : IEntityTypeConfiguration<ProductAttribute>
{
    public void Configure(EntityTypeBuilder<ProductAttribute> b)
    {
        b.ToTable("Attributes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Key).IsRequired().HasMaxLength(50);
        b.Property(x => x.Label).IsRequired().HasMaxLength(100);
        b.HasOne(x => x.Category).WithMany(c => c.Attributes).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.TenantID, x.CategoryId, x.Key }).IsUnique();
    }
}

public class ProductAttributeValueConfiguration : IEntityTypeConfiguration<ProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValue> b)
    {
        b.ToTable("AttributeValues");
        b.HasKey(x => x.Id);
        b.Property(x => x.ValueName).IsRequired().HasMaxLength(100);
        b.HasOne(x => x.Attribute).WithMany(a => a.Values).HasForeignKey(x => x.AttributeId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.TenantID, x.AttributeId, x.ValueName }).IsUnique();
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.BaseCost).HasPrecision(18, 4);
        b.Property(x => x.BasePrice).HasPrecision(18, 4);
        b.Property(x => x.Status).HasConversion<int>();
        b.HasOne(x => x.Category).WithMany(c => c.Products).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TenantID);
        b.HasIndex(x => new { x.TenantID, x.CategoryId });
    }
}

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> b)
    {
        b.ToTable("ProductVariants");
        b.HasKey(x => x.Id);
        b.Property(x => x.Sku).IsRequired().HasMaxLength(64);
        b.Property(x => x.Barcode).HasMaxLength(64);
        b.Property(x => x.CostPrice).HasPrecision(18, 4);
        b.Property(x => x.SellingPrice).HasPrecision(18, 4);
        b.HasOne(x => x.Product).WithMany(p => p.Variants).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        // Per-tenant uniqueness (different tenants may reuse the same SKU/Barcode).
        b.HasIndex(x => new { x.TenantID, x.Sku }).IsUnique();
        b.HasIndex(x => new { x.TenantID, x.Barcode }).IsUnique().HasFilter("\"Barcode\" IS NOT NULL");
    }
}

public class VariantAttributeMapConfiguration : IEntityTypeConfiguration<VariantAttributeMap>
{
    public void Configure(EntityTypeBuilder<VariantAttributeMap> b)
    {
        b.ToTable("VariantAttributeMap");
        b.HasKey(x => new { x.VariantId, x.ValueId });
        b.HasOne(x => x.Variant).WithMany(v => v.AttributeMap).HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Value).WithMany().HasForeignKey(x => x.ValueId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductMediaConfiguration : IEntityTypeConfiguration<ProductMedia>
{
    public void Configure(EntityTypeBuilder<ProductMedia> b)
    {
        b.ToTable("ProductMedia", t => t.HasCheckConstraint(
            "CK_ProductMedia_Target",
            "(\"ProductId\" IS NOT NULL) <> (\"VariantId\" IS NOT NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Url).IsRequired().HasMaxLength(1000);
        b.Property(x => x.MediaType).HasMaxLength(50);
        b.HasOne<Product>().WithMany(p => p.Media).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
    }
}
