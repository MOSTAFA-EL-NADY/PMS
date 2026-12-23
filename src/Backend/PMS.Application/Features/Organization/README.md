# Organization

The business itself and its branches. Holds the tenant-level settings behind Settings → General (business name, phone, read-only currency, main time zone) and Settings → Receipts (header line, closing message, what prints), and the branches behind the Stores screen (name, address, warehouse flag, active flag, branch time zone). Tax, payment methods and the discount limit live in `SalesAndPos`; loyalty in `Customers`.

## Endpoints

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/store?includeInactive&page&pageSize` | `GetStoresQuery` | `AnyAuthenticatedUser` | `PagedResult<StoreDto>` (active only unless `includeInactive=true`) |
| GET | `/api/store/totals` | `GetStoreTotalsQuery` | `stores.manage` | `StoreTotalsDto` (all, active, active warehouses — the stores screen's cards) |
| POST | `/api/store` | `CreateStoreCommand` | `stores.manage` | new store id (`Guid`) |
| PUT | `/api/store/{id}` | `UpdateStoreCommand` | `stores.manage` | `true`; 404 `STORE.NOT_FOUND` (from the controller when the handler returns false) |
| GET | `/api/settings/general` | `GetGeneralSettingsQuery` | `AnyAuthenticatedUser` | `GeneralSettingsDto` |
| PUT | `/api/settings/general/time-zone` | `SetTenantTimeZoneCommand` | `settings.manage` | `GeneralSettingsDto` |
| PUT | `/api/settings/general/business` | `UpdateBusinessProfileCommand` | `settings.manage` | `GeneralSettingsDto` |
| GET | `/api/settings/receipt` | `GetReceiptSettingsQuery` | any of `pos.sell`, `returns.create`, `sales.view.all`, `reports.sales`, `settings.manage` (whoever prints a receipt) | `ReceiptSettingsDto` |
| PUT | `/api/settings/receipt` | `UpdateReceiptSettingsCommand` | `settings.manage` | `ReceiptSettingsDto` |

All controllers are `[Authorize]`; the permission is checked by `AuthorizationBehavior` before validation.

## Use cases

- **GetStoreTotals** — the stores screen's cards, counted in one grouped query over every branch of the tenant (2026-12-21; the screen used to count the rows it had loaded).
- **GetStores** — paged, ordered by name; `includeInactive` for the management screen (pickers ask for active ones and walk the pages with `ApiService.getAll()`).
- **CreateStore** — trims name/address; time zone from the form or, if none, the tenant's main zone (`IBusinessTimeZones.TenantAsync`). Receipt and return counters start at 0.
- **UpdateStore** — rename, address, warehouse, active, time zone (`null` time zone leaves it unchanged). Stores are never deleted, only deactivated (sales, stock and users keep restrict FKs to them).
- **GetGeneralSettings** — one tenant row through `GeneralSettingsProjection`.
- **UpdateBusinessProfile** — business name (= `Tenants.Name`) and phone (blank → `null`).
- **SetTenantTimeZone** — the main zone. Branches keep their own zones; the main zone is the fallback for days and for "all branches" views.
- **GetReceiptSettings** — the tenant's row, or `ReceiptSettings.Defaults()` if never saved; adds the business phone from `Tenants.ContactPhone`.
- **UpdateReceiptSettings** — upsert (row created on first save); blank text → `null` (no line printed).

Each command is a single `SaveChanges`; nothing here needs an explicit transaction.

## Tables

| Entity | Table | Notes |
|---|---|---|
| `Tenant` | `Tenants` | `Name`, `ContactPhone`, `CurrencyCode` (ISO 4217, set at registration, read-only), `TimeZone` (IANA, required). `Slug` unique. Also holds `LastPurchaseOrderNumber`, `LastInternalBarcodeNumber` counters (used by other modules). |
| `Store` | `Stores` | Tenant-scoped; index on `TenantID`; FK to Tenants (cascade). `TimeZone` required. `LastReceiptNumber` / `LastReturnNumber` are bumped atomically by `ReceiptNumberAllocator` (`UPDATE … RETURNING`) for sales and returns. No unique index on name — uniqueness is checked in the handler. |
| `ReceiptSettings` | `ReceiptSettings` | One row per tenant (unique `TenantID`); `HeaderNote`, `FooterMessage` (default "Thank you for your purchase!"), `ShowStoreAddress`, `ShowBusinessPhone`, `ShowPoints` (all default on). |

Read by others: `Stores` is the FK target of `Users`, `SalesOrders`, `Returns`, `InventoryStock`, purchases and transfers (all composite `(TenantID, StoreId)`, restrict).

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Store name required, ≤ `FieldLengths.StoreName`; address ≤ `FieldLengths.Address` | `VALIDATION.*` | Create/UpdateStore validators |
| Store name unique per tenant, case-insensitive (it's how staff pick a branch) | `STORE.NAME_TAKEN` (param `name`) | Create/UpdateStore handlers |
| The last active store can't be deactivated | `STORE.LAST_ACTIVE_STORE` | `UpdateStoreCommandHandler` |
| A warehouse holds stock and sends it on but never sells: the till, its search and its scan refuse it | `STORE.WAREHOUSE_CANNOT_SELL` | `SalesAndPos/Common/PosStores.EnsureTillStoreAsync` |
| Time zone must be a known IANA id (`TimeZones.IsKnown`) | `COMMON.INVALID_TIMEZONE` (param `timeZone`) | `TimeZoneRules.KnownTimeZone` in the store and time-zone validators |
| Main time zone required | `VALIDATION.REQUIRED` | `SetTenantTimeZoneCommandValidator` |
| Business name required (spaces only refused), ≤ `FieldLengths.TenantName`; phone ≤ `FieldLengths.Phone` | `VALIDATION.*` | `UpdateBusinessProfileCommandValidator` |
| Header line ≤ `FieldLengths.ReceiptHeaderNote`, closing message ≤ `FieldLengths.ReceiptFooterMessage` | `VALIDATION.MAX_LENGTH` | `UpdateReceiptSettingsCommandValidator` |
| Store not found on update | `STORE.NOT_FOUND` (404) | `StoreController` (handler returns `false`) |
| Currency can't be changed after registration | — (no endpoint) | by design |
| Receipt labels print in English; header/footer are data and print as typed, any language | — | frontend `core/settings/receipt-settings.service.ts` |

Tenant not found in the settings handlers → 404 with `COMMON.UNEXPECTED` (should never happen with a valid token).
- **At the same moment** (2026-12-23, regression B09): branch names are unique per tenant ignoring case in the database too (`IX_Stores_TenantID_LowerName`); two saves at once: the second gets `STORE.NAME_TAKEN` (`Common/StoreNames` + `UniqueRaces.SaveCheckingAsync`).

## Calculations

Store totals: `Total` = every branch, `Active` = active branches (warehouses included), `ActiveWarehouses` = active branches marked warehouse. Days are decided elsewhere from these zones: a branch's `Stores.TimeZone`, else the main `Tenants.TimeZone` (`Common/Time/IBusinessTimeZones.ForStoreAsync`).

## Related

- Vault: `PMS_Memory/03 Features/Multi-Store & RBAC.md`, `PMS_Memory/01 Architecture/Multi-Tenancy.md`
- Plans: `docs/rbac-plan.md` (`stores.manage`, `settings.manage`); the Settings completion plan (`docs/settings-completion-plan.md`) is kept in the project folder, not in the repo
- Code outside the module: `Common/Time/` (`IBusinessTimeZones`, `TimeZoneRules`), `PMS.Domain/Common/TimeZones.cs`, `PMS.Infrastructure/Services/ReceiptNumberAllocator.cs`
