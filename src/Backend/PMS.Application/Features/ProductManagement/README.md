# ProductManagement

The product catalog: categories with their attributes (size, colour… in any script), products with one or
more variants (each variant is a sellable item with its own SKU, barcode, cost and selling price), internal
EAN-13 barcodes, and product images. The products list is one row per active variant and carries each
item's stock and stock status (judged per branch, the same way as the inventory page) plus, for users who
may see cost, its margin and a below-cost flag. Deleting a product only deactivates it, because stock,
transfer, purchase and sales rows point at its variants.

## Endpoints

Controllers: `ProductController` (`api/product`), `CategoryController` (`api/category`), `MediaController` (`uploads/...`). All are `[Authorize]`.

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/product?search&category&status&storeId&priceCheck&priceChangedSince&sort&page&pageSize` | `GetProductsQuery` | any of `catalog.manage`, `pricing.manage`, `purchasing.manage` | `PagedResult<ProductListItemDto>` (one row per active variant, with `PreviousPrice` / `PriceChangedAt`; a product with no active variant keeps one row, `IsSellable` false) |
| GET | `/api/product/bulk?search&category&status&storeId&priceCheck&priceChangedSince&inStockOnly&cursor&limit` | `GetProductsBulkQuery` | same as the list | `CursorPage<ProductListItemDto>` — the list's rows and filters (`Common/ProductListing`), in bulk pages by variant id, no count (shelf labels) |
| GET | `/api/product/labels/summary?search&category&status&storeId&priceCheck&priceChangedSince` | `GetLabelSummaryQuery` | same as the list | `LabelSummaryDto { itemCount, inStockItemCount }` — how many items the labels would be for, counted before any is downloaded. 404 `STORE.NOT_FOUND` |
| GET | `/api/product/below-cost-count` | `GetBelowCostCountQuery` | `catalog.cost.view` | `BelowCostCountDto` |
| GET | `/api/product/{id}` | `GetProductByIdQuery` | any of `catalog.manage`, `pricing.manage`, `purchasing.manage` | `ProductDetailDto`, or 404 `PRODUCT.NOT_FOUND` |
| POST | `/api/product` | `CreateProductCommand(SaveProductRequest)` | any of `catalog.manage`, `purchasing.manage` | new product id |
| POST | `/api/product/barcodes/internal` | `GenerateInternalBarcodeCommand` | any of `catalog.manage`, `purchasing.manage` | `GeneratedBarcodeDto` |
| PUT | `/api/product/{id}` | `UpdateProductCommand` | `catalog.manage` | `true`, or 404 `PRODUCT.NOT_FOUND` |
| DELETE | `/api/product/{id}` | `DeleteProductCommand` (soft delete) | `catalog.manage` | `true`, or 404 `PRODUCT.NOT_FOUND` |
| GET | `/api/product/{id}/media?page&pageSize` | `GetProductMediaQuery` | `catalog.manage` | `PagedResult<ProductMediaDto>` (primary first) |
| POST | `/api/product/{id}/media` (multipart `file`) | `UploadProductMediaCommand` | `catalog.manage` | `ProductMediaDto`; 400 `MEDIA.FILE_MISSING` from the controller; request body capped at `UploadLimits.MaxRequestBytes` (10 MB) |
| PUT | `/api/product/media/{mediaId}/primary` | `SetPrimaryProductMediaCommand` | `catalog.manage` | `true`, or 404 `MEDIA.NOT_FOUND` |
| DELETE | `/api/product/media/{mediaId}` | `DeleteProductMediaCommand` | `catalog.manage` | `true`, or 404 `MEDIA.NOT_FOUND` |
| GET | `/api/category?page&pageSize` | `GetCategoriesQuery` | `[AnyAuthenticatedUser]` | `PagedResult<CategoryDto>` (with attributes, by name) |
| POST | `/api/category` | `CreateCategoryCommand(Name, Attributes?)` | any of `catalog.manage`, `purchasing.manage` | category id (existing id when the name exists) |
| DELETE | `/api/category/{id}` | `DeleteCategoryCommand` | `catalog.manage` | `true`, or 404 `CATEGORY.NOT_FOUND` |
| POST | `/api/category/{id}/attributes` | `AddAttributeCommand(Key, Label)` | any of `catalog.manage`, `purchasing.manage` | `true` |
| DELETE | `/api/category/{id}/attributes/{key}` | `RemoveAttributeCommand` | `catalog.manage` | `true`, or 404 `CATEGORY.ATTRIBUTE_NOT_FOUND` |
| GET | `/uploads/{folder}/{tenantId}/{fileName}` | `GetMediaFileQuery` | `[AnyAuthenticatedUser]` | the file (`Cache-Control: private`, `nosniff`); other tenant / deleted / missing → 404 `MEDIA.NOT_FOUND` |

**Sorting** (`sort`, "-" first for descending; before paging, over every row): `name`, `sku`, `category`, `price`, `cost` (needs `catalog.cost.view`, else 403 `AUTH.FORBIDDEN`). Default: name, a product's variants together. Anything else → 400 `VALIDATION.INVALID_OPTION`.

`purchasing.manage` may create products, categories, attributes and barcodes so the purchase invoice screen can add a new item on the spot.

## Use cases

- `GetProducts` — paged active variants of products that aren't deleted, plus, for a product whose variants are all turned off, its default variant (else its first) with `IsSellable = false`, so it can still be opened and turned back on (2026-12-21); ordered by product name, primary first, then SKU; filters: search (name or SKU, trigram-indexed), category name, status, store, `priceCheck=below-cost`. Stock per page item is read in one extra query over `StockPositions`.
- `GetProductById` — product, all its variants (active first) with attribute values, and its images.
- `GetBelowCostCount` — count of active variants selling below cost, over the whole catalog (not paged).
- `CreateProduct` / `UpdateProduct` — save the product and reconcile its variants through `Common/ProductVariantSynchronizer` (one `SaveChanges`, so one transaction). Update keeps existing variants (matched by id, then by SKU) and deactivates the ones the request leaves out.
- `DeleteProduct` — sets `IsActive = false` on the product and every variant.
- `GenerateInternalBarcode` — takes the next number from `Tenants.LastInternalBarcodeNumber` (atomic `UPDATE … RETURNING`) and builds `Ean13.Internal(n)`; skips codes already typed on another item, up to `BarcodeLimits.MaxGenerateAttempts` (20). Only the counter is saved; the code becomes the item's when the item is saved.
- `CreateCategory` — creates the category and its attributes in one save; an existing name (any case) is reused and only missing attributes are added.
- `AddAttribute` / `RemoveAttribute` — add an attribute to a category (a no-op if the key exists) or delete one.
- `DeleteCategory` — hard delete.
- `UploadProductMedia` — writes the file through `IFileStorageService` (folder `products`, outside the web root), then the row; the first image becomes primary; if the row fails to save the file is deleted again.
- `SetPrimaryProductMedia` — makes one image primary and clears the others of that product.
- `DeleteProductMedia` — deletes the row (promotes the oldest remaining image if it was primary), then unlinks the file.
- `GetProductMedia` — paged images of a product.
- `GetMediaFile` — streams a stored image to its own tenant only.

## Tables

| Entity | Table | Read / written here | Keys and constraints that matter |
|---|---|---|---|
| `Category` | `Categories` | R/W | unique `(TenantID, Name)`; self FK `(TenantID, ParentCategoryId)` restrict |
| `ProductAttribute` | `Attributes` | R/W | FK `(TenantID, CategoryId)` cascade; unique `(TenantID, CategoryId, Key)` |
| `ProductAttributeValue` | `AttributeValues` | R/W | FK `(TenantID, AttributeId)` cascade; unique `(TenantID, AttributeId, ValueName)` |
| `Product` | `Products` | R/W | FK `(TenantID, CategoryId)` **restrict**; indexes `(TenantID, Name)`, `(TenantID, CategoryId)`; trigram GIN on `lower(Name)` (migration `SearchAndOrderingIndexes`) |
| `ProductVariant` | `ProductVariants` | R/W | FK `(TenantID, ProductId)` cascade; unique `(TenantID, Sku)`; unique `(TenantID, Barcode)` where not null; trigram GIN on `lower(Sku)` and `Barcode`; index `(TenantID, PriceChangedAt)` |
| `VariantAttributeMap` | `VariantAttributeMap` | R/W | PK `(VariantId, ValueId)`; FK to variant cascade, FK to value **restrict** |
| `ProductMedia` | `ProductMedia` | R/W | CHECK exactly one of `ProductId` / `VariantId`; both FKs composite, cascade |
| `InventoryStock`, `Store` | `InventoryStock`, `Stores` | R (products list stock) | see InventoryControl |
| `Tenant` | `Tenants` | W (`LastInternalBarcodeNumber` counter) | |

Every table is tenant-scoped (`ITenantScoped`, global query filter) and every FK between them is composite with `TenantID`, so the database rejects a cross-tenant reference.

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Name required, ≤ `FieldLengths.ProductName`; description ≤ `ProductDescription`; category required; price and cost ≥ 0 | `VALIDATION.*` | `Common/SaveProductRequestValidator` |
| Without a variant list, the scalar SKU is required (legacy single-variant path); each variant needs a SKU, cost and price ≥ 0 | `VALIDATION.*` | `SaveProductRequestValidator`, `SaveVariantRequestValidator` |
| Two variants of one request can't share a SKU or barcode (trimmed, case-insensitive) | `PRODUCT.SKU_DUPLICATE_IN_REQUEST` / `PRODUCT.BARCODE_DUPLICATE_IN_REQUEST` (param `sku` / `barcode`) | `SaveProductRequestValidator` |
| A SKU or barcode can't belong to another product of the tenant | `PRODUCT.SKU_TAKEN` / `PRODUCT.BARCODE_TAKEN` (param) | `ProductVariantSynchronizer` (handler) |
| The category must exist (matched by exact name) | `CATEGORY.NOT_FOUND` (param `category`) | Create/Update handlers |
| A product has at least one variant and exactly one primary (first active primary, else first active, else first line) | `PRODUCT.VARIANT_REQUIRED` | `ProductVariantSynchronizer` |
| Attribute values whose key is not an attribute of the product's category are dropped | — | `ProductVariantSynchronizer.ReplaceAttributeMapAsync` |
| Omitted variants are deactivated, never deleted | — | `ProductVariantSynchronizer.SyncAsync` |
| Attribute keys keep letters (any script), marks, digits, `_`, `-` (`AttributeKey.Normalize`); a key that normalizes to nothing is refused | `CATEGORY.ATTRIBUTE_KEY_REQUIRED` | `AddAttributeCommandValidator`, `CreateCategoryCommandValidator` |
| At most `CategoryLimits.MaxAttributesOnCreate` (10) attributes on create; no key twice | `VALIDATION.*` / `CATEGORY.DUPLICATE_ATTRIBUTE` (param `key`) | `CreateCategoryCommandValidator` |
| No free internal barcode within 20 tries or past `Ean13.MaxInternalSequence` | `PRODUCT.BARCODE_GENERATION_FAILED` | `GenerateInternalBarcodeCommandHandler` |
| `priceCheck` must be `below-cost`; `storeId` can't be the empty GUID; search ≤ `FieldLengths.SearchTerm` | `VALIDATION.INVALID` | `GetProductsQueryValidator` |
| A `storeId` that isn't one of the tenant's stores | 404 `STORE.NOT_FOUND` | `GetProductsQueryHandler` |
| The below-cost filter needs `catalog.cost.view` | 403 `AUTH.FORBIDDEN` | `GetProductsQueryHandler` |
| Cost, margin and `BelowCost` are `null` without `catalog.cost.view` (RBAC phase 4) | — | `GetProductsQueryHandler` |
| A saved selling price that differs from the one loaded stamps `PriceChangedAt` (UTC now) and `PreviousSellingPrice`; not on insert, not for the same price or other edits; every path (product edit, supplier invoice) | — | `Infrastructure/Persistence/Interceptors/TenantSaveChangesInterceptor` |
| `priceChangedSince` keeps items whose `PriceChangedAt` ≥ it (never-changed items have null and are left out) | — | `GetProductsQueryHandler` |
| Upload: file not empty, ≤ `FileStorageSettings.MaxFileSizeBytes` (default 5 MB), type in `AllowedContentTypes` (jpeg, png, webp, gif) | `MEDIA.FILE_EMPTY` / `MEDIA.FILE_TOO_LARGE` (`maxMb`) / `MEDIA.UNSUPPORTED_TYPE` (`allowed`) | `UploadProductMediaCommandValidator` |
| Upload target product must exist for this tenant | 404 `PRODUCT.NOT_FOUND` | `UploadProductMediaCommandHandler` |
| Media path must match `StoredMedia.FolderPattern` / `FileNamePattern` (no traversal) | `MEDIA.INVALID_PATH` | `GetMediaFileQueryValidator` |
| Media of another tenant, a deleted row or a missing file all answer the same 404 (never 403) | 404 `MEDIA.NOT_FOUND` | `GetMediaFileQueryHandler` |
- **In use** (2026-12-21): removing an attribute a saved variant has a value for is 400 `CATEGORY.ATTRIBUTE_IN_USE` (param `key`); deleting a category that still holds products or subcategories is 400 `CATEGORY.IN_USE` (handlers; both were FK 500s). A product's status must be `active` or `draft`, any casing (400 `PRODUCT.INVALID_STATUS`, validator).
- **At the same moment** (2026-12-22): two products saved with one SKU or barcode at the same moment: the second is told the value (B13). `PRODUCT.SKU_TAKEN`; `PRODUCT.BARCODE_TAKEN`. Where: `UniqueRaces.SaveCheckingAsync` + `ProductVariantSynchronizer.EnsureSkusAndBarcodesAreFreeAsync`.
- **At the same moment** (2026-12-22): one category added twice at the same moment: both get the same category (B13). Where: `CreateCategoryCommandHandler` runs once more.
- **Case** (2026-12-23, regression B09): category names are unique per tenant ignoring case in the database (`IX_Categories_TenantID_LowerName`), so "Shoes" and "shoes" saved at once make one category.

## Calculations

- **Margin %** (list): `ReportMath.MarginPercent(price − cost, price)`, only when cost > 0 and the caller may see cost.
- **Below cost** (`Domain/Pricing/BelowCost`): `cost > 0 && price < cost`; a cost of 0 means "not entered" and is never below. The same rule is a query expression (`BelowCost.Variant`) for the filter and the count, and is mirrored by `shared/utils/below-cost.ts`.
- **Stock on the products list**: per variant, `OnHand = Σ on hand` over the stores in scope; `StoreCount`, `LowStoreCount` (0 < on hand ≤ reorder point), `OutStoreCount` (on hand ≤ 0); status = `StockStatusCodes.ForStores` (out when out at every store, low when any store is low or out, else in stock). A store that never stocked an active item counts as out there.
- **At most 1,000 items per label print** (regression B06): the dialog first asks `GET /api/product/labels/summary` how many items match and how many are in stock at the branch. More than 1,000 in stock (`LABEL_PRINTING.maxItems`) shows an error and downloads nothing; when more than 1,000 match but fewer are in stock, only those in stock are listed (`inStockOnly=true`). One print also takes at most 1,000 labels (`maxPerPrint`).
- **Shelf labels from the Products screen**: the screen asks `GET /api/product/bulk` for every item its current filters match (`ProductsApi.listAll`) with the branch picked in the dialog; each item's suggested label count is its `Stock` there (≤ 0 → 0). Nothing is counted in the browser.
- **Internal barcode**: `"200"` + 9-digit sequence + EAN-13 check digit (`Domain/Common/Ean13`).
- Cost is **not** averaged here: the product form saves the cost as typed. The weighted average is applied by receipts, restocked returns and voids (`Common/Inventory/InventoryCostAveraging`, see Purchasing).

## Related

- Vault: [Product Catalog](<../../../../../PMS_Memory/03 Features/Product Catalog.md>)
- Plans: [rbac-plan](../../../../../docs/rbac-plan.md) (cost visibility, decision 3), [PMS Rules](<../../../../../docs/PMS Rules.md>)
- Frontend: `features/catalog/products/`, `features/management/categories/`, `shared/utils/sku.ts`, `mediaSrc` pipe
