---
tags: [feature, crm, loyalty]
status: done
---

# CRM & Loyalty

**Status: 🟢 built (2026-12-16, branch `feature/crm-loyalty`).** A real customer register (replacing the mock), a customer page with purchase history and the points ledger, manual point adjustments, a customer on a POS sale (search or quick-add, offline too), points earned per sale and taken back on void / return, four tiers, and **Settings → Loyalty**. **Paying with points** was added 2026-12-16 (branch `feature/points-redemption`, see "Paying with points" below). Protected by RBAC since 2026-12-18 (`customers.manage`; manual point adjustments need `loyalty.adjust`).

## Decisions (2026-12-16)
- **One `Name` field** (not first/last) — any language.
- **Phone or email required** (at least one; `CUSTOMER.CONTACT_REQUIRED`); phone optional on its own. Both unique per tenant: phone compared on its **digits** (`PhoneDigits`, any script's digits → Western, so `٠١٠٠…` = `0100…`), email case-insensitively.
- **Points on the full amount paid, tax included**: `floor(total / AmountPerPoint)` (default 1 point per 10.00). Off by default (`IsEnabled = false`) until the tenant switches it on.
- **A negative balance is allowed** (an adjustment or a reversal can take it below zero); the UI shows it in red.
- **Tiers** Bronze / Silver / Gold / Platinum from **lifetime points** against the tenant's thresholds (default 500 / 2,000 / 5,000; below Silver = Bronze). The tier is **computed, not stored**, so changing thresholds re-tiers everyone at once. Manual adjustments don't count toward lifetime points or the tier.
- **Loyalty off = no points anywhere at the till** (decision 2026-12-16): the tenant sets the amount per point (e.g. 100 = 1 point) or switches the program off in Settings → Loyalty. With it off, a customer can still be put on a sale, but the sale DTO carries `pointsEarned = 0` and `customerPointsBalance = null` (also on reprints of older sales), and the POS customer bar and picker show no points or tier (the flag is kept in the POS offline meta, so it holds offline). Balances and the ledger stay as they were and still show on the customer screens.
- Customers are **deactivated, never deleted** (sales keep pointing at them). A deactivated customer can't be put on a new online sale (`CUSTOMER.INACTIVE`).

## Points rules
- The **ledger** (`LoyaltyTransactions`) is the source of truth. `Customers.LoyaltyPoints` / `LifetimePoints` are a cache updated **atomically** (`UPDATE … SET LoyaltyPoints = LoyaltyPoints + n`, `LoyaltyLedger`) in the same transaction as the ledger row — concurrent sales for one customer never lose points.
- **Earn** — on checkout and offline sync, in the sale's transaction. An idempotent retry of a checkout doesn't earn twice.
- **Void** — reverses whatever the sale still holds (earned − already reversed).
- **Return** — proportional and cumulative: after each return the sale keeps `⌊earned × (total − refunded) / total⌋`; the difference is reversed (e.g. 51 points, two returns → 17 + 34). The entry carries both the sale and the return.
- **Offline sync** — a sale for a customer deactivated meanwhile still earns (it was sold); a customer the server doesn't know is **dropped from the sale**, which syncs anyway with `customerWarning = CUSTOMER.NOT_FOUND` (the till says so).
- **Adjustment** — signed, non-zero, ≤ 1,000,000, a reason required; idempotent on the entry id.

## Paying with points (2026-12-16)
- **A tender, not a discount** (decision): `PaymentMethod.Points`; the sale's tax is unchanged. Settings → Loyalty: `RedemptionEnabled` (needs loyalty on), `PointValue` (money per point, 4 decimals, default 0.10), `MinRedeemPoints` (default 100).
- **Online only, for the sale's customer, once per sale.** The payment carries `points`; its `amount` must be `round(points × PointValue)` (else `PAYMENT.AMOUNT_MISMATCH`). `Payments.Points` / `PointValue` keep what was spent and at what value.
- **Spent atomically**: `LoyaltyLedger.SpendAsync` deducts with `UPDATE … WHERE LoyaltyPoints >= n` — two tills can never spend the same points (`LOYALTY.INSUFFICIENT_POINTS`, `balance`, `points`). Ledger type `Redeem` (negative); spending never touches lifetime points or the tier.
- **Earning** is on the money paid only: `total − paid in points`.
- **Void** gives back every point spent (`RedeemReversal`, positive) and takes back what was earned. **Returns** give back the same share of spent points as of the sale refunded (cumulative, like earned-point reversals); `Returns.PointsRefunded` / `PointsRefundValue` record it, and the money handed back is `RefundTotal − PointsRefundValue`. Points are never a refund method (`PAYMENT.POINTS_NOT_REFUND_METHOD`).
- Refused: no customer `PAYMENT.POINTS_NEED_CUSTOMER`; bad points `PAYMENT.POINTS_INVALID`; switched off `LOYALTY.REDEMPTION_DISABLED`; below the minimum `LOYALTY.BELOW_MIN_REDEEM` (`min`); offline sync `PAYMENT.POINTS_OFFLINE`; settings `LOYALTY.POINT_VALUE_INVALID` / `MIN_REDEEM_INVALID` (`max`).
- Till: a **Points** tender appears in the payment dialog only with a customer, online, redemption on, and none spent yet; it shows the balance, a "use max" button (balance, capped at what is left to pay), what the points pay, and the server's rules client-side. Receipt prints `Points (N pts)`; sales history, returns detail, return wizard and slip show the points; the payment mix report has a Points row (refunds split between points and money).

## Endpoints
| Endpoint | |
|---|---|
| `GET /api/customers?search&tier&isActive` (paged) | A–Z; search by name / email (trigram) or phone digits |
| `GET /api/customers/totals` | active customers, by tier, points outstanding, average spend |
| `GET /api/customers/{id}` | profile + order count, net spend, last purchase, tier |
| `POST /api/customers` (optional client `id`, idempotent) / `PUT /{id}` / `PUT /{id}/active` | |
| `GET /api/customers/{id}/loyalty` (paged) | ledger, newest first, with receipt / return numbers |
| `POST /api/customers/{id}/loyalty/adjustments` | manual adjustment |
| `GET` / `PUT /api/loyalty/settings` | the tenant's rules (defaults when never saved) |
| `GET /api/pos/orders?customerId=` | purchase history (existing endpoint, new filter) |

Checkout / offline sync take `customerId`; `SalesOrderDto` adds `customerId`, `customer`, `pointsEarned`, `customerPointsBalance`; `ReturnDto.pointsReversed`.

Errors: `CUSTOMER.NOT_FOUND`, `CUSTOMER.INACTIVE`, `CUSTOMER.PHONE_TAKEN` (`phone`), `CUSTOMER.EMAIL_TAKEN` (`email`), `CUSTOMER.CONTACT_REQUIRED`, `CUSTOMER.PHONE_INVALID`, `LOYALTY.ADJUSTMENT_ZERO`, `LOYALTY.AMOUNT_PER_POINT_INVALID` (`max`), `LOYALTY.THRESHOLDS_ORDER` (`max`).

## Tables (migration `AddCustomersAndLoyalty`)
- `Customers` — Id, TenantID, Name (200), Phone (40), PhoneDigits, Email (256), Notes (1000), IsActive, LoyaltyPoints, LifetimePoints. Unique `(TenantID, PhoneDigits)` and `(TenantID, lower(Email))` (filtered NOT NULL); `(TenantID, Name)`; trigram GIN on name, email, phone digits.
- `LoyaltyTransactions` — Id, TenantID, CustomerId, Type (Earn / ReturnReversal / VoidReversal / Adjustment), Points (CHECK ≠ 0), SalesOrderId?, SalesReturnId?, UserId, Note (200), CreatedAt. Composite Restrict FKs; indexes by customer + date, order, return, user.
- `LoyaltySettings` — one row per tenant (unique TenantID): IsEnabled, AmountPerPoint (CHECK > 0), Silver/Gold/PlatinumThreshold (CHECK ascending).
- `SalesOrders.CustomerId` now has a composite FK to `Customers` (Restrict); index `(TenantID, CustomerId, TransactionDateTime DESC)`.

## Frontend
- `/customers`: KPIs from `/totals`, search, tier and status filters, pager, add/edit dialog, activate/deactivate; names link to the customer page.
- `/customers/:id`: points balance (red below zero) + lifetime points, orders, spend, last purchase, contact card, purchase history (links to `/sales?order=`), points ledger, **Adjust points** dialog, edit, (de)activate.
- POS: the cart's **customer bar** (`SaleCustomerComponent`) opens the **customer picker** (search; **New customer** quick-add with a client id). Online it searches the API; offline it searches the customers recently picked on this till (`PosRecentCustomers`, 50, in the offline snapshots store) and quick-add is disabled. The success screen shows points earned; the English receipt prints customer, points earned and balance (not on an offline sale — the server works them out at sync).
- Sales history: customer column and link in the detail, points earned; `?order=<id>` opens a sale. Returns detail and return slip show points taken back.
- Settings → **Loyalty** (`LoyaltySettingsComponent`): on/off, amount per point, tier thresholds.
- Code: `core/api/customers.api.ts`, `core/models/customer.models.ts`, `features/customers/` (list, `customer-form/`, `customer-detail/`), `features/pos/customer/`, `features/management/settings/loyalty-settings/`. Mock customers removed from `StaticDataService`.

## Localization
Namespaces `customers.*` (incl. `form`, `detail`, `ledger.type.*`, `adjust`), `pos.customer.*`, `pos.offline.customerDropped`, `settings.sections.loyalty`, `settings.loyalty.*`, `sales.history.pointsEarned`, `returns.pointsReversed`, `errors.CUSTOMER.*`, `errors.LOYALTY.*`, new `fields.*` (en + ar). Names, emails and notes are data in any script; phones render LTR; tier and ledger type are codes; the receipt is English.

## Tests
- Unit: `LoyaltyRulesTests` (points, tiers, reversal math, phone digits incl. Arabic-Indic / Persian), `CustomerValidationTests`.
- Integration (18): `CustomersTests` (CRUD, Arabic data, contacts unique by digits / case, filters, totals, tenant isolation) and `LoyaltyTests` (settings + codes, earn + receipt fields, idempotent retry, inactive / unknown customer, void, proportional returns, adjustments below zero, re-tiering, offline earn + drop, 8 concurrent sales, switching loyalty off hides points from sales but keeps balances).
- e2e: POS spec (online + offline sale with a customer, points after sync, customer page; Settings → Loyalty at 100 per point, then off — no points on the picker, customer bar, success screen or receipt, online and offline); features spec Arabic walkthrough (loyalty settings, Arabic customer with Arabic-Indic phone, duplicate phone refused, POS sale earns 17, adjustment to −3); localization audit (list, dialogs, customer page, adjust dialog, POS picker, Settings → Loyalty in en + ar).

## Not built
Segmented / targeted promotions, marketing messages, customer import, merging duplicates, birthdays / preferences.

## Related
[[POS & Checkout]] · [[Returns & Refunds]] · [[Offline Sync]] · [[Database Schema]] §6 · [[Localization]] · [[Implementation Status]]

## Regression fixes (2026-12-22)

- **Regression B08, B13 (2026-12-22):** the same customer or points adjustment sent twice at the same moment is saved once; two customers with one phone or email at the same moment: the second gets `CUSTOMER.PHONE_TAKEN` / `CUSTOMER.EMAIL_TAKEN`.
