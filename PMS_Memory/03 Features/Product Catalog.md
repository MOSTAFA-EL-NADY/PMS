---
tags: [feature, catalog, products]
status: built-core
---

# Product Catalog

**Status: 🟢 core built** (Phase 1 — the first feature delivered). `ProductController` and `CategoryController` are fully wired with real CQRS handlers; `features/catalog/products/` and `features/management/categories/` use the real API, not mock data.

## What's actually implemented
- **Products**: full CRUD — `GetProductsQuery` (paged, search/category/status filters), `GetProductByIdQuery`, `CreateProductCommand`, `UpdateProductCommand`, `DeleteProductCommand`, each with a FluentValidation validator
- **Categories**: `GetCategoriesQuery`, `CreateCategoryCommand`, `DeleteCategoryCommand`, plus **category-scoped attributes**: `AddAttributeCommand` / `RemoveAttributeCommand`
- The **category-scoped attribute model is the key design idea** of this module: each `Category` defines its own `ProductAttribute` types (e.g. Shoes → Size/Color/Brand; Electronics → Type/Voltage) rather than one global attribute list

## Data model
See [[Database Schema]] §2 for full detail. Key point: `Products.BaseCost`/`BasePrice` are **defaults**; `ProductVariants.CostPrice`/`SellingPrice` are **authoritative** once a variant sets its own value.

## Gaps vs. the full spec
- **Variant matrix**: only a single primary variant per product exists in the UI today. The size×color combinatorial matrix (`VariantAttributeMap`) that the schema supports isn't exposed yet — no way to generate/edit multiple SKUs per product from the UI.
- **Product media**: `ProductMedia` entity exists in the schema, but there's no upload endpoint or UI.
- **Barcode field** missing from the add/edit product modal (SKU is handled, Barcode is not surfaced yet).
- No multi-store initial stock assignment when creating a product.
- Seasonal/trend tagging — not started.
- Barcode/QR SKU generator — described in architecture (`BarcodeGeneratorService`) but not confirmed wired to the catalog UI.

## Business rule to enforce
A variant's `VariantAttributeMap` entries must reference `AttributeValues` whose parent `Attribute.CategoryID` matches the variant's product's `CategoryID`. PostgreSQL can't express this with a plain FK, so it's enforced in the application layer via FluentValidation — if you touch variant-creation logic, keep this check.

## Related
[[Database Schema]] · [[Backend Architecture]] · [[Inventory Management]] · [[Implementation Status]]
