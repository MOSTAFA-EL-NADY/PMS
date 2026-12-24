---
tags: [feature, offline, pos]
status: in-progress
---

# Offline Sync

**Status: 🟢 backend + POS frontend done (2026-10-31); 🔴 offline app start (service worker) not built.** An open POS keeps selling with no connection, queues sales in IndexedDB and syncs them on reconnect. Reloading or opening the app offline still fails — there is no service worker yet.

## Built — `POST /api/pos/sync` (`SyncOfflineSalesCommand`)
- **Request** `SyncOfflineSalesRequest { sales[] }`, each `OfflineSaleRequest`: device `id` (idempotency key), `storeId`, optional `cashierUserId` (defaults to the syncing user), `customerId`, `transactionDateTime` (device clock, UTC), `lines[]` **as charged** (`variantId, quantity, unitPrice, taxRatePercent, taxRateId?`), `payments[]` (same rules as checkout — shared `PaymentRequestValidator`).
- **Response** `200` with `results[]` per sale: `status` code `synced` / `duplicate` (already recorded — drop it from the device) / `rejected` (+ coded `error`); `number` = the receipt number the server assigned; `stockShortfalls` = SKUs this sale took below zero.
- **Recorded as it happened — NOT re-priced:** device prices and tax are kept (totals recomputed from them by `SalesOrder.AddLine`), inactive/draft items and deactivated stores/cashiers are accepted, `TransactionDateTime` = device time, `SyncedAt` = server time. Stock goes out via `InventoryStock.RemoveAllowingShortfall` — **may go negative**; the negative balance is the discrepancy to count and correct.
- **One transaction per sale** (not per batch — a deviation from the original spec below, so one bad sale never blocks the rest), processed **oldest first** so receipt numbers follow sale order. Rejected sales roll back and don't consume a receipt number.
- **Rejections (per sale):** `STORE.NOT_FOUND` (incl. another tenant's store), `SALE.UNKNOWN_ITEM`, `SALE.UNKNOWN_CASHIER`, `PAYMENT.AMOUNT_MISMATCH`, `COMMON.CONCURRENCY_CONFLICT` (an online till touched the same stock row — resend later). A race between two syncs of the same sale resolves to `duplicate`.
- **Whole batch 400 (malformed device data):** empty, more than `SaleLimits.MaxSyncBatchSize` (100) → `SALE.SYNC_BATCH_TOO_LARGE {max}`, same id twice → `SALE.SYNC_DUPLICATE_ID`, sale time more than `SaleLimits.SyncClockSkewMinutes` (5) in the future → `VALIDATION.LESS_THAN_OR_EQUAL`, plus the line/payment shape rules.
- Line name/SKU are snapshotted from the catalog **at sync time**, not sent by the device.
- **Discounts** (2026-12-16): each line carries its `discounts[]` **as charged** (`promotion` or `line`; an unknown promotion id is kept as a name only), plus the sale's `orderDiscount`, which the server re-splits over the lines (deterministic). A discount above the line → rejected `DISCOUNT.EXCEEDS_PRICE`; a typed discount taking the whole line → `DISCOUNT.FREE_ITEM`; a sale discounted to 0 → `DISCOUNT.FREE_SALE` (the till refuses both first). The till keeps the promotions in its offline snapshot (`PosOfflineMeta.promotions`).
- **Points** are never spent offline: the till hides the tender (and refuses to queue a sale that has one); the sync request refuses it with `PAYMENT.POINTS_OFFLINE`.
- Tests: `OfflineSyncTests` (6).

## Built — frontend (2026-10-31)
- **`core/offline/connectivity.service.ts`** — `online` = browser online **and** API reachable. `connectivityInterceptor` (API URLs only) marks the API unreachable on any status-0 failure and reachable on any answer, so a server that's down counts as offline too.
- **`core/offline/offline-db.ts`** — tiny IndexedDB wrapper, DB `pms-offline`: store `sales` (key = order id) and `snapshots` (key `<tenantId>:items:<storeId>` / `<tenantId>:meta`).
- **`core/offline/offline-sales.service.ts`** (root; started by `ShellComponent`, so syncing happens from any screen) — the queue. `enqueue` writes to IndexedDB **before** the sale is shown as done (if it can't, the cashier gets `pos.offline.saveFailed` and nothing is sold). `syncNow` sends pending sales oldest first in batches of `OFFLINE_POS.syncBatchSize` (100, mirrors `SaleLimits.MaxSyncBatchSize`); triggers: reconnect (effect on `online`), every `OFFLINE_POS.retryMs` (15 s), app start, "Sync now". `synced`/`duplicate` → deleted; `rejected` → kept with the `ApiError`, except `COMMON.CONCURRENCY_CONFLICT` which stays pending. A batch-level 400 (one malformed sale) is retried one sale at a time so only that sale is held back. While the network is up but the API isn't answering, the 15 s tick probes `GET tax-rate/default`.
- **`features/pos/offline/pos-offline-catalog.service.ts`** — snapshot of every sellable item with stock per store (`GET /pos/items?inStockOnly=false` all pages via `PosApi.allItems` — sold-out items too, so an offline scan of one says it is out of stock), refreshed when the POS opens online, on store switch and after every sync; online sales decrement it locally. Stores, categories and the tax rate are cached as `meta`. Offline **search** (name/SKU/barcode contains, category; only items whose estimated stock is above zero, like the online grid — an item sold out offline leaves the grid) and **scan** (exact barcode, else case-insensitive SKU — same rule as the API, same `POS.ITEM_NOT_FOUND` error) run locally. **Stock is an estimate** = snapshot − quantities in queued sales; its status is re-judged with the same rule as the server (out ≤ 0, low ≤ the store's reorder point, `estimateStockStatus` in `pos.models.ts`; `PosItemDto.reorderPoint` since 2026-12-18 — before, an item sold down offline stayed "in stock" until it hit 0).
- **POS** — offline badge + banner; grid/scan/tax/stores/categories fall back to the snapshot on a network error; checkout goes to the queue when offline **or when the online checkout fails with a network error** (same order id — if the server had recorded it, sync answers `duplicate`, so it is never sold twice). Success screen: "Sale saved on this device", `Offline ref XXXXXXXX` (last 8 hex of the id, `OFFLINE_POS.referenceLength`). Printed receipt: `Offline ref`, `*** OFFLINE SALE ***`, "Receipt number assigned on sync". A chip shows waiting / needs-attention counts and opens **`OfflineQueueDialogComponent`**: queued sales (reference, time, store, total, state), rejection reason translated at display time, **Send again**, **Sync now**, and sales synced this session with their real `#n` and stock shortfalls. After a sync the POS flashes `pos.offline.synced` / `pos.offline.syncedShortfall` and re-reads stock.
- **Customers offline** (2026-12-16): a queued sale keeps its `customerId` (and name, for the receipt); the picker searches the customers recently picked on this till (`PosRecentCustomers`, snapshot key `recentCustomers`); quick-add is off. Points are worked out at sync. A customer the server doesn't know is dropped from the sale, which still syncs; the result carries `customerWarning` and the POS adds `pos.offline.customerDropped`. See [[CRM & Loyalty]].
- **Manually verified (2026-10-31):** the user stopped the API and rang up sales in their own browser — offline badge/banner, local search/scan, stock estimate, offline success screen and receipt, and the queue dialog all worked as designed.
- Queue records carry `tenantId`; only the signed-in tenant's sales are shown/synced, each with its own `cashierUserId`.
- **Tests (e2e, `pos.spec.ts`):** sell offline (local search/scan/estimate, cash + card), queue dialog, reconnect → receipt numbers #6/#7 in history; a sale beyond server stock → shortfall notice and stock −2; checkout response lost (`route.fetch` then abort) → queued, probe brings the till back, sync = duplicate, stock taken once; a sale with an unknown item injected into IndexedDB → rejected with `SALE.UNKNOWN_ITEM` translated, Send again keeps it. Localization audit renders the offline POS, offline success and queue in en + ar.

## Still to build
- A separate track, [[Desktop Offline]] (planned, not started), covers a shop with no network at all: Electron + portable PostgreSQL on one PC.
- **Offline app start:** no service worker — reloading or opening the app offline fails (queued sales are safe and sync next time it opens online). Add `@angular/service-worker` caching the app shell, `public/i18n/{en,ar}.json` and fonts.
- Offline sales don't appear in Sales history until synced; there is no manager-wide view of rejected sales across devices (only on the device that holds them).
- No `navigator.storage.persist()` request yet — the browser may evict IndexedDB under storage pressure.

## Spec
Each store operates independently offline. Sales taken while offline are never deleted or lost — they're queued locally and reconciled centrally once connectivity returns.

### Flow
1. **Connection lost** — POS UI stays fully functional; local transactions are flagged `OFFLINE`; inventory levels are held locally for checkout validation only (not authoritative)
2. **Offline sale completed** — written to local IndexedDB via an Angular service, assigned a **client-generated UUID** (this is why [[Database Schema]] specifies UUID PKs for `SalesOrders`/`SalesOrderLines`/`Payments` — no server round-trip needed to get an ID, and no collision risk when multiple devices sync later)
3. **Connection restored** — app initiates (or prompts for) sync automatically
4. **Batch upload & reconciliation** — queued `OFFLINE` transactions sent to the .NET API in chronological order; API validates each against current central state (mainly inventory) and commits via a single DB transaction per batch; local inventory is reconciled against the **final central stock count**, not the locally-held estimate
5. **Final status** — local `OFFLINE` flag cleared per record; central dashboards immediately reflect the synced sales

### Conflict resolution
Offline sales are always treated as valid and are never deleted. Conflicts are entirely about **inventory quantity** (e.g. two stores independently sold the last unit while both offline) — resolved server-side by processing the batch under normal ACID transaction rules and letting the final stock count settle wherever the totals put it, not by picking a "winner" sale.

## What to build
- Backend: ✅ done (see above) — note it deliberately does **not** reuse checkout's re-pricing and stock check
- Frontend: an Angular service wrapping IndexedDB for local sale storage, a network-status listener to trigger sync on reconnect, and a queue/retry mechanism for partial-batch failures

## Localization
- (Not built yet) The service worker must cache `public/i18n/{en,ar}.json` (and the Arabic font) so an offline cashier never sees raw keys.
- Sync failures for queued sales keep their API **error codes** so they can be shown translated later, in whichever language the user has then. ✅ done — rejections are stored as `ApiError` and translated in the queue dialog. UI keys: `pos.offline.*` (en + ar); the printed offline receipt is English like every receipt.
- Timestamps of offline sales are stored as ISO/UTC and formatted with `appDate` at display time.

## Related
[[POS & Checkout]] · [[Database Schema]] (UUID PK rationale) · [[Tech Stack]] · [[Localization]] · [[Implementation Status]]

## Regression fixes (2026-12-22)

- **Regression B01 (2026-12-22):** the till's offline copy comes from `GET /api/pos/items/snapshot` in bulk cursor pages of 5,000, one request at a time (scans and checkout never queue behind it; before, 588 parallel requests made the first scan wait 105–115 s on a 120,000-item catalog). Downloaded whole once (and again after 24 h); otherwise updated in place with `changedSince` = the last copy's server `asOf` (changed items + `removedIds`) when the till opens, every hour while the app is open (owner's choice) and after offline sales sync. A branch change stops the old download. Tests: `BulkListTests`, e2e `bulk-lists.spec.ts`.

- **Refresh overlap (2026-12-24):** a refresh of the till's copy asks for changes from 5 minutes before the last copy (`SaleLimits.SnapshotOverlapMinutes`): a save is stamped when it starts, so one that committed after the copy was read used to be missed until the daily full download.
