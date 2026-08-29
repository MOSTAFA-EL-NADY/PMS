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
- **Variant matrix**: a product carries many variants, each with its own SKU, barcode, cost and price.
  - `SaveProductRequest.Variants` (a `List<SaveVariantRequest>`) is the authoritative shape. The legacy scalar `Sku`/`Barcode`/`AttributeValues` fields still work when `Variants` is empty — `ProductVariantSynchronizer.NormalizeAsync` collapses both into one list, stamping the existing primary variant's id so a scalar-only update still edits rather than duplicates.
  - **All matrix rules live in `ProductVariantSynchronizer`** (`Features/ProductManagement/Common/`), shared by the create and update handlers. If you touch variant logic, touch it there.
  - UI: the product modal has a variant table (per-row SKU/barcode/attributes/cost/price/active, radio for primary) plus a **matrix generator** — type comma-separated values per category attribute axis and it expands the cartesian product, skipping combinations that already exist.
- **Product media** (images):
  - `GET /api/product/{id}/media`, `POST /api/product/{id}/media` (multipart `file`), `PUT /api/product/media/{mediaId}/primary`, `DELETE /api/product/media/{mediaId}`
  - Storage goes through `IFileStorageService`; `LocalFileStorageService` (offline/dev path) writes to `wwwroot/uploads/products/{tenantId}/{guid}.ext` — **swap this implementation for blob storage, don't change callers**
  - `ProductMedia.Url` is stored **root-relative**; the Angular side prefixes `environment.mediaBaseUrl`. Never store absolute URLs — they break on a host change.
  - First image uploaded becomes `IsPrimary`; deleting the primary promotes the next-oldest; `ProductListItemDto.ImageUrl` carries the primary image so the grid shows a real thumbnail
  - Limits live in `FileStorageSettings` (5 MB, jpeg/png/webp/gif), enforced by `UploadProductMediaCommandValidator`

## Data model
See [[Database Schema]] §2 for full detail. Key point: `Products.BaseCost`/`BasePrice` are **defaults**; `ProductVariants.CostPrice`/`SellingPrice` are **authoritative** once a variant sets its own value.

## Gaps vs. the full spec
- No multi-store initial stock assignment when creating a product.
- Images can only be added to a **saved** product — the create modal has no upload step (needs a product id first).
- Uploaded files are served as **unauthenticated static files** — random GUID names, but anyone with the URL can fetch one. Fine for catalog photos; revisit before storing anything sensitive.
- Seasonal/trend tagging — not started.
- Barcode/QR SKU generator — described in architecture (`BarcodeGeneratorService`) but not confirmed wired to the catalog UI.

## Business rules to enforce
- A variant's `VariantAttributeMap` entries must reference `AttributeValues` whose parent `Attribute.CategoryID` matches the variant's product's `CategoryID`. PostgreSQL can't express this with a plain FK, so it's enforced in the application layer — `ProductVariantSynchronizer.ReplaceAttributeMapAsync` silently skips attribute keys not defined on the product's category. Keep that check if you rewrite variant logic.
- **Variants are deactivated, never deleted.** Omitting a variant from a save payload sets `IsActive = false`; inventory, transfer and (eventually) sales lines reference variants with `DeleteBehavior.Restrict`. Queries that show variants to users filter on `IsActive`.
- A product always has **exactly one primary variant** — the synchronizer picks the first active line if the payload marks none.
- SKUs and barcodes are checked for duplicates both *within* the payload and against other products in the tenant, so a clash returns a message naming the value instead of a unique-index 500.
- ⚠️ **Attribute values must be resolved through the synchronizer's cache, not a fresh DB query per variant.** A matrix shares values across variants ("S" appears in every colour), and a query can't see a `ProductAttributeValue` added moments earlier but not yet saved — resolving per-variant inserts duplicates and violates `IX_AttributeValues_TenantID_AttributeId_ValueName`. This shipped as a live 500. Covered by `VariantsSharingAttributeValues_DoNotDuplicateThem` — note that test has to assert the `ProductAttributeValues` **row count** directly, because EF InMemory doesn't enforce the unique index and the round-tripped DTO looks correct either way (the first version of the test passed with the bug present).

## Related
[[Database Schema]] · [[Backend Architecture]] · [[Inventory Management]] · [[Implementation Status]]
