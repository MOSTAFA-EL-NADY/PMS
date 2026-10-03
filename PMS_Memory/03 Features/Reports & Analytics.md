---
tags: [feature, reports, dashboard]
status: not-started
---

# Reports & Analytics

**Status: 🔴 not started.** `ReportController` exists but has no real logic yet. `features/dashboard/` and `features/reports/` render mock KPI data from `StaticDataService`.

## Spec
Real-time dashboards (daily/weekly/monthly sales), inventory reports (aging stock, slow-moving items), P&L summaries, product performance tracking, sales trend/seasonality insights, exportable reports (PDF/Excel).

## Planned reporting aggregations (via SQL views/stored procs, not app-layer loops)
1. **Daily Sales Summary View** — aggregates `SalesOrders` + `Payments` by Day/Store/PaymentMethod, net of `Returns`
2. **Inventory Valuation Table** — scheduled/triggered, `InventoryStock` levels × authoritative `ProductVariants.CostPrice`
3. **Profitability View** — joins `SalesOrderLines` (SellingPrice net of tax/discount) with `ProductVariants.CostPrice` for Gross Margin %

All of these are blocked on [[POS & Checkout]] existing, since they read from `SalesOrders`/`SalesOrderLines`.

## Manager dashboard shape (see [[Core User Flows]] Flow 3)
KPI cards first (Total Sales, Transactions, Average Order Value, Returns Total — must load fastest and be visually dominant), then a payment-method breakdown (Cash/Card/Wallet %), then stock alerts (Low Stock, High Return Rate, Unusually Low Sales Volume), then a profit drill-down sorted by Gross Margin %.

## Design note
All reporting queries must remain **tenant-filtered** — this is just the standard [[Multi-Tenancy]] rule, but worth repeating for aggregate/summary queries specifically since it's easy to accidentally write a cross-tenant `GROUP BY` when building a view.

## Localization
The mock dashboard and reports are fully localized (KPIs, trends with signed `appPercent`, weekday labels as `common.weekdays.*` codes, period pills as `common.periods.*`).
- **Reports follow the signed-in user's language** (product decision).
- Report APIs must return **numbers, ISO dates and codes** — the UI formats and translates.
- **Server-generated exports (PDF/Excel/CSV) are the open question:** with no UI to resolve codes, either generate them client-side or add server-side translations for column headers/codes in the requesting user's language. Decide before building exports.

## Related
[[POS & Checkout]] · [[Multi-Tenancy]] · [[Database Schema]] §3 (Reporting & Analytics Schema Considerations) · [[Localization]] · [[Implementation Status]]
