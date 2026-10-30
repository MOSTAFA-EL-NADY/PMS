---
tags: [feature, offline, pos]
status: in-progress
---

# Offline Sync

**Status: 🟡 backend contract done, frontend not started.** `POST /api/pos/sync` is built and tested; the Angular side (IndexedDB queue, reconnect listener, offline receipt) is not. POS order ids are already UUIDv7 generated on the device (`shared/utils/uuid.ts`).

## Built — `POST /api/pos/sync` (`SyncOfflineSalesCommand`)
- **Request** `SyncOfflineSalesRequest { sales[] }`, each `OfflineSaleRequest`: device `id` (idempotency key), `storeId`, optional `cashierUserId` (defaults to the syncing user), `customerId`, `transactionDateTime` (device clock, UTC), `lines[]` **as charged** (`variantId, quantity, unitPrice, taxRatePercent, taxRateId?`), `payments[]` (same rules as checkout — shared `PaymentRequestValidator`).
- **Response** `200` with `results[]` per sale: `status` code `synced` / `duplicate` (already recorded — drop it from the device) / `rejected` (+ coded `error`); `number` = the receipt number the server assigned; `stockShortfalls` = SKUs this sale took below zero.
- **Recorded as it happened — NOT re-priced:** device prices and tax are kept (totals recomputed from them by `SalesOrder.AddLine`), inactive/draft items and deactivated stores/cashiers are accepted, `TransactionDateTime` = device time, `SyncedAt` = server time. Stock goes out via `InventoryStock.RemoveAllowingShortfall` — **may go negative**; the negative balance is the discrepancy to count and correct.
- **One transaction per sale** (not per batch — a deviation from the original spec below, so one bad sale never blocks the rest), processed **oldest first** so receipt numbers follow sale order. Rejected sales roll back and don't consume a receipt number.
- **Rejections (per sale):** `STORE.NOT_FOUND` (incl. another tenant's store), `SALE.UNKNOWN_ITEM`, `SALE.UNKNOWN_CASHIER`, `PAYMENT.AMOUNT_MISMATCH`, `COMMON.CONCURRENCY_CONFLICT` (an online till touched the same stock row — resend later). A race between two syncs of the same sale resolves to `duplicate`.
- **Whole batch 400 (malformed device data):** empty, more than `SaleLimits.MaxSyncBatchSize` (100) → `SALE.SYNC_BATCH_TOO_LARGE {max}`, same id twice → `SALE.SYNC_DUPLICATE_ID`, sale time more than `SaleLimits.SyncClockSkewMinutes` (5) in the future → `VALIDATION.LESS_THAN_OR_EQUAL`, plus the line/payment shape rules.
- Line name/SKU are snapshotted from the catalog **at sync time**, not sent by the device.
- Tests: `OfflineSyncTests` (6).

## Still to build (frontend)
- IndexedDB queue service; `navigator.onLine` / failed-request detection to switch the POS into offline mode; sync on reconnect in batches of at most 100; keep `rejected` sales and surface them (translated `error.code`) to a manager.
- **Offline receipt:** the server number doesn't exist yet when an offline sale is printed — print a provisional reference (e.g. last 8 hex of the device id) and show the real `#n` after sync.
- Local stock estimate for the offline grid; refresh from the server after sync.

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
- The service worker must cache `public/i18n/{en,ar}.json` (and the Arabic font) so an offline cashier never sees raw keys.
- Sync failures for queued sales keep their API **error codes** so they can be shown translated later, in whichever language the user has then.
- Timestamps of offline sales are stored as ISO/UTC and formatted with `appDate` at display time.

## Related
[[POS & Checkout]] · [[Database Schema]] (UUID PK rationale) · [[Tech Stack]] · [[Localization]] · [[Implementation Status]]
