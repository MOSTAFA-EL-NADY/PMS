---
tags: [feature, catalog, products]
status: built-core
---

# Product Catalog

**Status: 🟢 core built** (Phase 1 — the first feature delivered). `ProductController` and `CategoryController` are fully wired with real CQRS handlers; `features/catalog/products/` and `features/management/categories/` use the real API, not mock data.

## What's actually implemented
- **Products**: full CRUD — `GetProductsQuery` (paged, search/category/status filters), `GetProductByIdQuery`, `CreateProductCommand`, `UpdateProductCommand`, `DeleteProductCommand`, each with a FluentValidation validator
- **Categories**: `GetCategoriesQuery`, `CreateCategoryCommand`, `DeleteCategoryCommand`, plus **category-scoped attributes**: `AddAttributeCommand` / `RemoveAttributeCommand`
  - `CreateCategoryCommand(Name, Attributes?)` (PR #32, merged 2026-12-18) can create the category's attributes in the same save: `[{ label, key? }]`, key from `AttributeKey.Normalize` (any script), at most `CategoryLimits.MaxAttributesOnCreate` = 10, duplicate keys → 400 `CATEGORY.DUPLICATE_ATTRIBUTE` (param `key`). An existing name (case-insensitive) is reused and gets only the attributes it lacks. Used by the purchase New item dialog.
- The **category-scoped attribute model is the key design idea** of this module: each `Category` defines its own `ProductAttribute` types (e.g. Shoes → Size/Color/Brand; Electronics → Type/Voltage) rather than one global attribute list
- **Variant matrix**: a product carries many variants, each with its own SKU, barcode, cost and price.
  - `SaveProductRequest.Variants` (a `List<SaveVariantRequest>`) is the authoritative shape. The legacy scalar `Sku`/`Barcode`/`AttributeValues` fields still work when `Variants` is empty — `ProductVariantSynchronizer.NormalizeAsync` collapses both into one list, stamping the existing primary variant's id so a scalar-only update still edits rather than duplicates.
  - **All matrix rules live in `ProductVariantSynchronizer`** (`Features/ProductManagement/Common/`), shared by the create and update handlers. If you touch variant logic, touch it there.
  - UI: the product modal has a variant table plus a **matrix generator** — type comma-separated values per category attribute axis and it expands the cartesian product, skipping combinations that already exist.
  - **Variant table columns**: `Default` (radio) = the primary variant, the one the products list shows and checkout uses by default. `Sellable` (checkbox) = `IsActive`; unchecking stops it being sold while keeping its stock and history. The `✕` removes it from the payload, which the backend turns into a deactivation. These were originally rendered as `★` and `On`, which nobody could interpret.
  - **SKU from attributes** (2026-12-18): a new variant row's SKU is built automatically from the product name (its words, `-` between them, as many whole words as fit in `SKU_PREFIX_MAX_LENGTH` = 20, in any script) and its attribute values in the category's order (`قميص كتان` + XL → `قميص-كتان-XL`; a value of several words is split too: Navy Blue → `NAVY-BLUE`), de-duplicated against the other rows (`-2`, `-3`). It keeps following the name and values until the user types a SKU in that row; existing variants are never renamed. For a new product the matrix prefix follows the name until edited. One rule in `shared/utils/sku.ts` (`buildSku`, `skuPrefixFromName`, `uniqueSku`), shared with the purchase New item dialog. **2026-12-19 fix:** words used to be glued together (`قميصكتان-XL`, `بنطلونميلتون-L-كحلي`); now every word keeps its place, Arabic is kept rather than transliterated (labels encode the barcode; an Arabic SKU without a barcode prints as text), SKU inputs use `dir="auto"` and SKUs show in `<bdi>`, so an Arabic SKU reads right to left in order on English screens too. Saved SKUs are not rewritten. Tests: `e2e/sku.unit.spec.ts`, `e2e/new-item-sku-cost.spec.ts`, `MultilingualDataTests.GeneratedArabicSkus_WithWordSeparators_RoundTripAndStayUniquePerTenant`.
  - **SKU prefix**: the generator has an editable prefix with a live example SKU. It defaults to the first variant's SKU *with that variant's own attribute values stripped out* — for `ERPAPORA-EURA-POSTER-30-ML` (or, saved before 2026-12-19, `ERPAPORA-EURAPOSTER-30ML`) whose attributes are Erpapora / Eura Poster / 30 ML, the prefix is empty and generated SKUs follow the same pattern. A product saved with a glued SKU (`بنطلونميلتون-L`) keeps that root for its new variants (`بنطلونميلتون-M`). Using the whole SKU as the root (the original behaviour) appended a second combination onto one already there, producing `ERPAPORA-EURAPOSTER-30ML-ERPAPORA-EURAPOSTER-100ML`. Generated SKUs are also de-duplicated against SKUs the product already uses.
  - **Cost**: `CostPrice` and the default cost (`BaseCost`, from the primary variant) move with deliveries as a weighted average — see [[Purchasing & Suppliers]]. Editing the cost by hand on the form still sets it directly.
- **Product media** (images):
  - `GET /api/product/{id}/media`, `POST /api/product/{id}/media` (multipart `file`), `PUT /api/product/media/{mediaId}/primary`, `DELETE /api/product/media/{mediaId}`
  - Storage goes through `IFileStorageService`; `LocalFileStorageService` (offline/dev path) writes to `App_Data/media/uploads/products/{tenantId}/{guid}.ext` — **outside the web root** (`FileStorage:RootPath` overrides; an old `wwwroot/uploads` is moved there once at startup) — **swap this implementation for blob storage, don't change callers**
  - **Serving is authenticated** (2026-12-16): `MediaController` answers `GET /uploads/{folder}/{tenantId}/{fileName}` — the stored URL itself — `[Authorize]`; `GetMediaFile` query: malformed folder/name → 400 `MEDIA.INVALID_PATH` (validator: exact stored shape, no traversal), another tenant's id, a deleted row or a missing file → 404 `MEDIA.NOT_FOUND` (never 403). `Cache-Control: private, max-age` (`FileStorageSettings.CacheMaxAgeSeconds`, 1 day) + `nosniff`. Covered by `MediaFileTests` and `e2e/media.spec.ts`
  - `ProductMedia.Url` is stored **root-relative**; the Angular side shows it with the `mediaSrc` pipe (`MediaService`: HttpClient + auth interceptor → `blob:` URL, cached per session, cleared on sign-in/out). Never a plain `<img src>` — it carries no token. Never store absolute URLs — they break on a host change.
  - First image uploaded becomes `IsPrimary`; deleting the primary promotes the next-oldest; `ProductListItemDto.ImageUrl` carries the primary image so the grid shows a real thumbnail
  - Limits live in `FileStorageSettings` (5 MB, jpeg/png/webp/gif), enforced by `UploadProductMediaCommandValidator`

## Data model
See [[Database Schema]] §2 for full detail. Key point: `Products.BaseCost`/`BasePrice` are **defaults** used only to seed new variants; `ProductVariants.CostPrice`/`SellingPrice` are **authoritative** — they are what actually sells.

⚠️ **Never show `BasePrice` as a product's price.** The products grid did exactly that while taking its SKU and attribute badges from the primary variant, so a product whose default was 800 and whose primary sold at 500 displayed 800.

## The products grid lists VARIANTS, not products

`GetProductsQuery` returns **one row per active variant** — a four-size product yields four rows, each with its own SKU, price, attributes and stock. This replaced an aggregated product-per-row view, because every aggregate on that row misrepresented something.

- `ProductListItemDto.Id` is the parent **product** id (what Edit opens) and **repeats across rows**; `VariantId` is the row's unique key. The Angular `@for` must `track p.variantId` — tracking by product id throws on duplicate keys.
- Paging and `totalCount` are over **variants**, so `pageSize` counts variants.
- Deactivated variants never appear.
- `VariantCount` and `IsPrimary` are carried so a repeated product name can be labelled ("Default of 4 variants" / "One of 4 variants").
- Covered by `ProductList_ReturnsOneRowPerActiveVariant` and `ProductList_ExcludesDeactivatedVariants`.

## Stock on the products grid — one rule, from the server (2026-12-18)

The user decided: **one definition of low / out everywhere**. Before, the grid called a row "low" when its stock *added up over every branch* was under 10 (`PRODUCT_LOW_STOCK_THRESHOLD`, in the browser) — so an item at 3 in one branch and 40 in another was "in stock", and the inventory page disagreed. That rule is gone.

- `GET /api/product?storeId=` (optional). Stock and its status come from `InventoryControl/Common/StockPositions` — the positions the inventory page counts: every stock row plus a zero position for an active variant never stocked at an active store. Each branch is judged on its own: out at ≤ 0, low at ≤ that branch's reorder point (default 15), else in stock (`StockStatusCodes.For`).
- One branch picked → `Stock` = on hand there, `StockStatus` = that branch's status (exactly the inventory page's).
- Every branch → `Stock` = the total, `StockStatus` = `out` when out in every branch, `low` when low or out in **any** branch (`StockStatusCodes.ForStores`), plus `StoreCount`, `LowStoreCount`, `OutStoreCount`; the grid adds "Low or out in 1 of 2 branches" when only some need stock.
- Unknown / other tenant's store → 404 `STORE.NOT_FOUND`; empty id → 400 `VALIDATION.INVALID`. Stock is read for the page's variants only (one grouped query).
- **The grid is paged by the server** (50 a page, `PAGE_SIZES.products`; pager under the table). Before, the page loaded the first 200 variants and searched / filtered those in the browser, so item 201+ could never be found. Search (debounced), category and status now go to the API; the branch picker keeps `?store=` in the address like the inventory page.
- Tests: `ProductStockStatusTests` (all-stores vs one store, matches the inventory list position by position, a raised reorder point turns it low, 260 variants over 6 pages with search and category over all of them, 404/400), `ReportChangeTests.ForStores_*` (unit), `e2e/products-stock.spec.ts` (en + ar, 55 products over 2 pages).

## Cost, margin and selling below cost (2026-12-19)

The user asked for the products page to show selling price **and** cost, and for a warning when an item sells below what it cost (some items do, on purpose).

- **One rule** — `Domain/Pricing/BelowCost`: below cost = selling price **<** cost, and a cost of 0 (none entered) is never below; equal is at cost. `BelowCost.Variant` is the same rule as an EF expression, so lists and counts are judged by the database. The frontend mirror is `shared/utils/below-cost.ts` (only for warnings while typing / ringing up).
- **Products list** (`GET /api/product`): `Cost`, `MarginPercent` ((price − cost) ÷ price × 100 via `ReportMath.MarginPercent`, null when no cost is entered) and `BelowCost` — all **null without `catalog.cost.view`** (fixed: the list used to send cost to anyone who could open it). `?priceCheck=below-cost` keeps only items below cost (server-side, paged); without cost view → 403 `AUTH.FORBIDDEN`; another value → 400 `VALIDATION.INVALID` (`ProductManagement/Common/PriceChecks`).
- **Count** — `GET /api/product/below-cost-count` (`GetBelowCostCountQuery`, `[RequiresPermission(catalog.cost.view)]`): active variants below cost over the whole catalog. The page shows it as a red "N sell below cost" toggle beside the filters; pressing it applies the filter.
- **Grid**: Cost and Margin columns (cost viewers only), a red "Below cost" badge under the price, negative margin in red.
- **Form**: a live warning under the default price/cost, and under the variant table listing the SKUs priced below their cost (their price box turns red). It warns only — saving is allowed (decided with the user).
- POS and purchases warnings: see [[POS & Checkout]] and [[Purchasing & Suppliers]].
- Tests: `BelowCostTests` (integration: flags/margins, filter + count with 61 rows over pages, deactivated items, no cost view, POS cost per role), `Pricing/BelowCostTests` (unit), `e2e/below-cost.spec.ts` (en + ar, Arabic data).

## Gaps vs. the full spec
- No multi-store initial stock assignment when creating a product.
- Images can only be added to a **saved** product — the create modal has no upload step (needs a product id first).
- Offline POS shows only images the browser already has (this session's blobs, or its private HTTP cache within a day); others show no picture. Caching image blobs in IndexedDB would close this.
- Seasonal/trend tagging — not started.
- Internal barcode generator — **built 2026-12-18**: "Generate barcode" in the variant row fills an empty barcode with the tenant's next `200…` EAN-13 (`POST /api/product/barcodes/internal`, see [[Purchasing & Suppliers]] phase 2). Barcodes can still be typed or scanned. QR codes are not generated; POS scanning of existing EAN-13/QR codes works.

## Attribute display order is by Label — everywhere

`AttributeValues` is a `Dictionary<string,string>`, so **the order it is built in is the order it serializes and renders in**. Any projection that builds one must sort first, or sibling variants render their badges differently ("size, type, color" on one row, "color, size, type" on the next).

The canonical order is the attribute's **Label**, matching `GetCategoriesQueryHandler` — which is also what orders the variant-table columns, so badges and columns agree. Applied in `GetProductsQueryHandler`, `GetProductByIdQueryHandler` and `GetInventoryQueryHandler`:

```csharp
Attrs = v.AttributeMap
    .OrderBy(m => m.Value!.Attribute!.Label)
    .Select(...)
```

`GroupBy` preserves first-occurrence order, so the sort survives into the dictionary. **If you add another query that projects attribute values, sort it the same way** — covered by `VariantAttributes_ComeBackInAStableOrder`.

## Business rules to enforce
- A variant's `VariantAttributeMap` entries must reference `AttributeValues` whose parent `Attribute.CategoryID` matches the variant's product's `CategoryID`. PostgreSQL can't express this with a plain FK, so it's enforced in the application layer — `ProductVariantSynchronizer.ReplaceAttributeMapAsync` silently skips attribute keys not defined on the product's category. Keep that check if you rewrite variant logic.
- **Variants are deactivated, never deleted.** Omitting a variant from a save payload sets `IsActive = false`; inventory, transfer and (eventually) sales lines reference variants with `DeleteBehavior.Restrict`. Queries that show variants to users filter on `IsActive`.
- A product always has **exactly one primary variant** — the synchronizer picks the first active line if the payload marks none.
- SKUs and barcodes are checked for duplicates both *within* the payload and against other products in the tenant, so a clash returns a message naming the value instead of a unique-index 500.
- ⚠️ **Attribute values must be resolved through the synchronizer's cache, not a fresh DB query per variant.** A matrix shares values across variants ("S" appears in every colour), and a query can't see a `ProductAttributeValue` added moments earlier but not yet saved — resolving per-variant inserts duplicates and violates `IX_AttributeValues_TenantID_AttributeId_ValueName`. This shipped as a live 500. Covered by `VariantsSharingAttributeValues_DoNotDuplicateThem` — note that test has to assert the `ProductAttributeValues` **row count** directly, because the round-tripped DTO looks correct either way (the first version, written on EF InMemory, passed with the bug present). Tests now run on real PostgreSQL, where the unique index also rejects it.

## Shelf labels from the Products screen (2026-12-21)

When a selling price changes, the barcode stays (the POS reads the price from the database at scan time, so old stock already sells at the new price); only the printed shelf label is stale. The owner asked for a way to reprint labels without a purchase order.

- **Price change record (option A, the owner's pick):** `ProductVariants.PriceChangedAt` (timestamptz, null) and `PreviousSellingPrice` (numeric 18,4, null), migration `VariantPriceChange`, index `(TenantID, PriceChangedAt)`. Stamped in one place, `TenantSaveChangesInterceptor`, when a saved variant's `SellingPrice` differs from the value loaded, so every path is covered (product edit through `ProductVariantSynchronizer`, a new price on a supplier invoice). Not on insert, not for the same price, not for other edits. Rows from before the migration are null until their price next changes. No full history table (option B was declined).
- **Filter:** `GET /api/product?priceChangedSince=<instant>` keeps items whose `PriceChangedAt` ≥ it, on the server, together with search, category, status, below-cost and branch. `ProductListItemDto` carries `PreviousPrice` and `PriceChangedAt`. The screen's date field is a day in the business's main zone, turned into its start instant with `startOfDayIn` (`core/time/zoned-date.ts`); with it set, the price column shows "was X".
- **Print labels** (header button, always shown): takes every item the screen's filters match, all pages (`ProductsApi.listAll` → `ApiService.getAll`), and opens the shared label dialog (`shared/components/label-print/`, moved from `features/purchases/label-print/`; it now takes generic `LabelLine[]`, PO detail maps its received lines). Count per item = units on hand at the branch picked in the dialog (default: the screen's branch, else the first active one; 0 for an item out there), editable. Each row shows the old price when there is one. Labels show the selling price, not a running promotion.
- **Access:** same as the Products list (catalog.manage, pricing.manage or purchasing.manage); no cost on the label or in its data.
- **Tests:** integration `PriceChangeTests` (6: no stamp on new items, stamp on a price edit only for that variant, other edits and the same price aren't changes, a second change keeps the price just before it, the filter leaves out older changes and counts every row over two pages, branch stock and search together) and +1 assertion in `PurchaseInvoiceTests` (an invoice's price change is stamped). e2e `product-labels.spec.ts` (ar + en: all products counted at the main branch then another, "price changed since" on the list and in the dialog, print captured with the new price); the dialog is in the localization audit.

## Localization
🟢 Fully localized; product/category/attribute **data may be in any language**:
- Attribute keys keep Unicode letters/marks/digits (`AttributeKey.Normalize` — `\p{L}\p{M}\p{N}_-`), so `مقاس`, `Größe`, `颜色` are valid keys. Covered by `AttributeKeyTests` and `MultilingualDataTests`.
- The variant generator splits values on `,` `،` `，` and keeps non-Latin values in generated SKU parts.
- Product status is a code (`active`/`draft` → `products.status.*`); prices use `money` and the price labels name the tenant currency.
- Cost / below cost: `products.margin`, `products.noMargin`, `products.belowCost.{badge,count,formWarning,variantWarning}`, `pos.belowCost`, `purchases.belowCostWarning`. No new error codes.
- Stock status is a code from the API (`inventory.status.*`); the branch picker and the "low or out in N of M branches" note are `products.stockAt`, `products.stockAllStores`, `products.storesNeedingStock`.
- Labels from the Products screen: `products.printLabels`, `products.priceChangedSince`, `products.clearPriceChanged`, `products.priceChangedOn`, `products.wasPrice`; the shared dialog's keys moved from `purchases.labels.*` to `labels.*` (+ `subtitlePurchase`, `subtitleProducts`, `nothingToPrint`, `branch`, `which`, `scope*`, `wasPrice`, `product`, `fileTitle`). No new error codes.
- Errors: `PRODUCT.*`, `CATEGORY.*`, `MEDIA.*` codes (e.g. `SKU_TAKEN` with the SKU as a param).
- Barcode generator (not built yet): output is a technical code — no translation, but its UI and errors follow the checklist in [[Localization]].

## Related
[[Database Schema]] · [[Backend Architecture]] · [[Inventory Management]] · [[Localization]] · [[Implementation Status]]

## Regression fixes (2026-12-22)

- **Regression B06 (2026-12-22):** Print labels reads the items through `GET /api/product/bulk` (same filters as the list, `Common/ProductListing`, cursor pages, sorted on the device by name / default variant / SKU). Until 2026-12-24 it asked before preparing more than 2,000 items; a big shop that said yes waited 116 s and then the browser froze for 343 s, for a print over the limit anyway.
- **At most 1,000 items per label print (2026-12-24, the owner's rule):** `GET /api/product/labels/summary` counts the matching items and those in stock at the branch first. More than 1,000 in stock (`LABEL_PRINTING.maxItems`) shows `labels.tooManyItems` and downloads nothing; a larger catalog with fewer in stock lists only those (`product/bulk?inStockOnly=true`), and none in stock says `labels.noneInStock`. Printing in batches was declined.
- **Regression B13 (2026-12-22):** two products saved with one SKU or barcode at the same moment: the second gets `PRODUCT.SKU_TAKEN` / `PRODUCT.BARCODE_TAKEN` with the value, not 500. A category added twice at the same moment is made once and both get it.
- **Regression B09, B12 (2026-12-23):** category names unique ignoring case in the database; the Products page filters with a list instead of a button each above 12 categories (`CATEGORY_LIMITS.filterPillsMax`).
