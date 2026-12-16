---
tags: [feature, reports, dashboard]
status: done
---

# Reports & Analytics

**Status: 🟢 built (2026-11-21, branch `feature/reports-dashboard`).** The dashboard and `/reports` read real sales, returns and stock through `ReportController`. **Net profit** built 2026-11-21 (Profit tab, see [[Expenses]]). Not built: stock aging by receipt date, scheduled reports. No permission check yet — anyone signed in sees costs and margins (RBAC is planned as the last phase).

## Rules every report shares (`Features/Reporting/Common/SalesFacts`)
- **A sale** = a `SalesOrder` in [from, to) whose status is not `Voided` (partly/fully returned sales still count — their returns come off separately).
- **A return counts on its own date and in the store that took it back**, not on the sale's date.
- **Money is tax-exclusive**: gross sales = Σ `SubTotal`; refunds come off as their tax-exclusive share, `qty × (LineTotal − TaxAmount) / Quantity` of the original line. Net sales = gross − refunds net. `RefundTotal` (tax included) is shown separately, as are payment-method amounts (tax included).
- **Cost = cost at the time of sale**: `SalesOrderLines.UnitCost`, copied from `ProductVariants.CostPrice` by checkout and offline sync. Lines sold before the migration were back-filled with the then cost and carry `IsCostEstimated = true`; reports flag any period/item that includes one.
- Gross profit = net sales − (cost sold − cost returned). Margin % = profit / net sales (null when net sales are 0).
- Previous period = the same length immediately before `from`.
- Days are grouped by PostgreSQL in the **user's browser time zone** (`timezone(tz, instant)::date`, via the `ReportDbFunctions.LocalDate` DbFunction registered in `ApplicationDbContext`) — exact across DST. Tenants still have no time zone setting.
- Range limit `ReportLimits.MaxRangeDays` = 367; the UI sends [local midnight, local midnight) as UTC instants.
- Aggregation runs in SQL (EF `GroupBy`, `Concat` of sale and return lines), never in C# loops. Fact queries never join catalog tables — aggregate per variant first, then look up names/categories (see the performance findings below). No views/materialized tables yet — add them behind the same endpoints if a tenant's reports get slow.

## Endpoints (`ReportController`, `api/report`, all `[Authorize]`, read-only)
| Endpoint | Returns |
|---|---|
| `GET summary?from&to&storeId` | `SalesSummaryDto`: current + previous `PeriodTotalsDto` (sale count, items sold/returned, gross sales, tax, return count, refund total/net, net sales, average sale, cost of goods, gross profit, margin), payment mix (received/refunded/net per method, zeros included), `hasEstimatedCost` |
| `GET sales-trend?from&to&storeId&timeZone` | every local day in the range (zeros filled) with sale count and net sales |
| `GET categories` (paged) | net sales, units, gross profit per category |
| `GET stores` (paged) | sale count, gross, refunds net, net per store |
| `GET products?sort=netSales\|quantity\|profit\|margin` (paged) | units, net sales, cost, profit, margin, `costEstimated` per variant |
| `GET inventory-valuation` (paged) + `/totals` | stock on hand (> 0) × current cost and selling price, per variant / overall |
| `GET profit?from&to&storeId&timeZone` | P&L: net sales − cost of goods = gross profit − expenses (by category) = net profit, with previous period; store = own expenses only — see [[Expenses]] |
| `GET suppliers?from&to&storeId&timeZone` (paged) + `/suppliers/totals` | per supplier: deliveries, units & value received, paid (payment days in `timeZone`, removed payments out), **owed now**, avg days ordered → first delivery, on-time % (first delivery ≤ expected date); totals + owed-by-age totals |
| `GET suppliers/aging?storeId&timeZone` (paged) | owed now per supplier: not delivered yet / 0–30 / 31–60 / 61–90 / 90+ days since the goods arrived (positive balances only) |
| `GET cost-changes?from&to&storeId` (paged) | deliveries whose unit cost differs from the previous delivery of the item (any supplier), biggest relative change first |
| `GET slow-movers?days=30` (paged) | in stock, no non-voided sale in the last N days (1–365), with last sold date |

Errors: `REPORT.INVALID_RANGE`, `REPORT.RANGE_TOO_LONG` (param `maxDays`), `REPORT.INVALID_TIMEZONE` (`timeZone`), `REPORT.INVALID_SORT` (`sort`); paging → the usual `VALIDATION.*`.

## Frontend
- **Dashboard** (`features/dashboard`): Today / 7 days / 30 days, store picker; KPI cards with % change vs previous period (refunds: up is bad); daily trend (today → last 7 days); low stock (out + low from the inventory API); recent sales (sales history API); payment-mix donut; top 5 products → `/reports`.
- **Reports** (`features/reports`): tabs **Sales** (KPIs, stat strip, trend, categories, payment methods, stores), **Products** (sortable, paged, `*` = estimated cost), **Stock** (valuation totals + table, slow movers 30/60/90/180 days). Periods: today, 7 / 30 days, this month, custom (two date inputs; an invalid or too-long range is caught client-side). Stock tab ignores the period.
- `core/api/reports.api.ts`, `core/models/report.models.ts`, `features/reports/report-period.ts` (local-day ranges), `paged-table.ts`, `report-pager.component.ts`. Mock dashboard/report data removed from `StaticDataService`.

## Localization
- Namespaces `dashboard.*`, `reports.*` (periods, tabs, kpi, stats, sort, columns, stock), `errors.REPORT.*` — en + ar.
- Category, product, store names shown as typed; methods/statuses translated from codes; dates via `appDate` (new `dayMonth` style for chart axes); money/percent via pipes. Charts and tables follow RTL.
- **Exports (built 2026-11-21) — decided: generated in the browser, in the signed-in user's language.** Export menu on `/reports` → **Excel (.xlsx)** via write-excel-file 4.1.17 (MIT, lazy-loaded chunk, ~18 KB transferred; replaced ExcelJS 4.4.0 on 2026-12-16 because ExcelJS pulled in vulnerable packages and is no longer maintained; document properties via its `meta` feature) or **PDF** via the browser's print dialog ("Save as PDF") from an A4 print iframe — the browser shapes Arabic and lays out RTL, no PDF library/fonts. Exports the visible tab with every row (pages walked with `ApiService.getAll`), same period/store/sort/slow-mover days. Sales → sheets Summary (current + previous), Daily sales, Categories, Payment methods, Stores; Products → one sheet; Stock → Totals, Valuation, Slow movers. Numbers stay numbers (`#,##0.00 "USD"`, `0.0%`, real dates), frozen header row, auto-filter, sheets right-to-left for Arabic, sheet names sanitised to 31 chars, ASCII file names (`report-sales-2026-11-01_2026-11-21.xlsx`). Code: `features/reports/export/` (model, pure builders, `excel-export.ts` — `buildSheets` is plain data and `writeWorkbook` takes the writer, so Node tests use `write-excel-file/universal-single-thread` and read the file back with `e2e/support/read-xlsx.ts` (fflate + fast-xml-parser, dev-only) — `pdf-export.ts`, `ReportExportService`). Keys `reports.export.*`. No backend change.

## Tests
- Integration `ReportsTests` (8): voids out / returns netted / cost snapshot survives a later cost change; return counted on its own day vs previous period; products / categories / stores with two stores and Arabic names; estimated-cost flag; trend grouped in Africa/Cairo vs UTC; valuation and slow movers; coded errors; tenant isolation.
- Unit `ReportRulesTests`: previous period, margin math, period / time-zone / sort validators.
- e2e: `features.spec.ts` "dashboard and reports…" (Arabic data); localization audit covers dashboard (today, month), reports sales / bad range / products / stock in en + ar.
- **Heavy e2e `reports.spec.ts` (`@heavy`, 21 tests, 2026-11-21):** seeds one tenant through the real API (`e2e/support/report-data.ts`) — 72 items in 30 categories (60 selling, 2 last sold 45 days ago, 10 never sold), 3 stores (C stock-only), **~1,200 sales over 90 days synced as offline sales** (the only API that takes a past sale time; `REPORT_E2E_SALES=5000` for a heavier run), 20 checkout sales today (3 voided), 4 returns today (one of a 10-day-old sale, one at another store, a 4-unit line returned 2 + 2), and a purchase receipt raising three costs after they sold. An independent oracle in the same file recomputes every figure in TypeScript; the browser runs in **Asia/Tokyo** so local days ≠ UTC days. Covers: dashboard today/7/30 (cards, previous period, change direction, trend bars, top 5, payment mix, low stock, recent sales incl. voided), per-store dashboard, all report periods, store-B return attribution, 90-day custom range (90 bars, ≤ 15 labels, 30 categories over 2 pages, stores table), reversed / over-367-day ranges refused client-side with **zero** report requests, products 62 rows × 3 pages × 4 sorts, netted returns, cost change keeps past margins but revalues stock, stock totals + valuation per store, slow movers 30/60/90/180, Arabic RTL scan with heavy data, full-year speed budget (< 2 s per endpoint), tenant isolation. Skip with `npm run e2e -- --grep-invert @heavy`.
- Export tests: `e2e/report-export.unit.spec.ts` (7 Node-only tests of builders/writers via the Playwright runner — the project has no Karma tests); heavy spec downloads each tab's .xlsx and compares every cell with the oracle, checks the PDF print document (print() stubbed), and the Arabic RTL workbook; localization audit scans the open export menu in en + ar.
- **Demo tenant to browse:** `npm run seed:reports-demo` (in `src/Frontend`; `playwright.demo.config.ts` + `e2e/demo/reports-demo.seed.ts`) creates a NEW tenant with the same data set (default 5,000 sales, `REPORT_DEMO_SALES` to change) and writes its sign-in details to `src/Frontend/reports-demo.local.json` — git-ignored (`*.local.json`), throwaway local test credentials, never printed.
- **Performance findings (2026-11-21):**
  1. *Dev SQL logging* — the dev API logged every SQL statement at Information to the console; with stdout on a slowly-drained pipe (desktop preview pane) requests stalled ~5 s. **Fixed:** `Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command = Warning` in `appsettings.Development.json` (summary ~270 → ~45 ms).
  2. *Bad plan on fresh data* — **fixed 2026-11-21.** Right after a tenant bulk-loads rows (before autovacuum's ANALYZE), joining sale lines to ProductVariants/Products — every key sharing the constant TenantID — made PostgreSQL cross-join Products × SalesOrders (≈4.5 M rows; products ~1.2 s per query). A first fix (aggregate per variant, then JOIN the catalog) fixed products but categories got worse (7 s): the planner put the per-variant aggregate on the inner side of a nested loop and recomputed it 5,184 times. Final shape: `LineFact` carries **no catalog data**; products groups by VariantId and loads names for the page only; categories groups by VariantId and gets each item's category through a **scalar subquery** in the per-variant projection, then rolls up per category. Fresh-tenant timings now: categories 15–39 ms, products 13–24 ms (5,000-sale tenant ≤ 22 ms). Rule of thumb for future reports: aggregate first, then look up catalog data per aggregated row — never join catalog tables into the fact query.

## Related
[[POS & Checkout]] · [[Returns & Refunds]] · [[Inventory Management]] · [[Database Schema]] · [[Localization]] · [[Implementation Status]]

## Supplier reports (Reports phase 2b, 2026-11-21)
**Suppliers** tab on `/reports` (period + store filter + export): cards (goods received, paid, owed now, owed over 90 days), per-supplier table, owed by age with a total row, cost changes. No new tables. Rules: "owed" restates `PurchaseOrder.AmountToPayOf` (ordering → order total, received/closed → what arrived, minus paid; drafts/cancelled owe nothing) and is **as of today** whatever the period; age counts from the **first delivery** of the order (orders with nothing delivered are a separate column; overpaid orders are left out of the buckets); cost changes compare with the **previous delivery of the item from any supplier**; no previous-period comparison. Store filter follows each order's delivery store. Per-supplier figures are correlated subqueries on the small suppliers table; delivery time / on-time are computed in memory for the page. Code `Reporting/Common/SupplierFacts.cs`, `SupplierAging.cs`; use cases `GetSupplierReport`, `GetSupplierReportTotals`, `GetSupplierAging`, `GetCostChanges`. Tests: `SupplierAgingTests` (unit), `SupplierReportsTests` (4 integration), export unit test, Arabic features step, localization audit.
