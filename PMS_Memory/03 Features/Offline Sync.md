---
tags: [feature, offline, pos]
status: not-started
---

# Offline Sync

**Status: 🔴 not started** on either side. No IndexedDB integration in the Angular app, no `/pos/sync` endpoint. Blocked on [[POS & Checkout]] existing first.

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
- Backend: a sync endpoint (e.g. `POST /api/pos/sync`) accepting a batch of `PendingSync`-status orders, running them through the same checkout transaction logic as an online sale, in original chronological order
- Frontend: an Angular service wrapping IndexedDB for local sale storage, a network-status listener to trigger sync on reconnect, and a queue/retry mechanism for partial-batch failures

## Localization
- The service worker must cache `public/i18n/{en,ar}.json` (and the Arabic font) so an offline cashier never sees raw keys.
- Sync failures for queued sales keep their API **error codes** so they can be shown translated later, in whichever language the user has then.
- Timestamps of offline sales are stored as ISO/UTC and formatted with `appDate` at display time.

## Related
[[POS & Checkout]] · [[Database Schema]] (UUID PK rationale) · [[Tech Stack]] · [[Localization]] · [[Implementation Status]]
