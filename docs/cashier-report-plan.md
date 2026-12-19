# Cashier report — plan (Dec 19 2026)

Status: approved by Mostafa on Dec 19 2026 (all 8 decisions as suggested); built in this PR.

## 1. Cashier report (new "Cashiers" tab in /reports)

### Decisions (suggested defaults)
1. **Who sees it:** owner + manager see every cashier (all branches or one). A cashier sees only their own row (to close their drawer). Request needs any of `reports.sales` / `pos.sell`; without `sales.view.all` the answer holds the caller only. For a cashier the Reports screen shows only this tab.
2. **Whose money:** a sale counts for the user who rang it up (`CashierUserId`); a return for the user who processed it (`SalesReturn.UserId`); a collected balance for the user who collected it — needs a new column `Payments.ReceivedByUserId` (old rows backfilled with the sale's cashier, so old collections count for the seller).
3. **Which day:** sale by sale time, return by return time, collection by collection day (#43 rule).
4. **Figures per cashier (no cost/profit):** sales count, average sale, sales after discount (tax excl.), discounts (and how much was manual), returns (count + amount), net sales, money taken by method (cash / card / wallet / points, sales + collections), collections of remaining balances, cash refunded, expected cash in drawer = cash taken − cash refunded, still owed on their sales of the period, voided sales (count + amount, by sale date), offline sales flagged for review.
5. **Layout:** server totals cards for all cashiers in scope; paged table with the main columns (cashier, sales, net sales, discounts, returns, cash, card+wallet, collections, expected cash, owed); clicking a row shows all of that cashier's figures.
6. **Filters:** existing period picker + branch. Sorted by net sales, highest first.
7. **Export:** existing Excel/PDF button exports the tab with every figure.
8. **Not in scope:** shifts (open/close, counted cash vs expected). Needs a Shift table; separate phase later.

### Code
- Domain: `Payment.ReceivedByUserId` (+ FK (TenantID, ReceivedByUserId) → Users, index). Set in checkout, offline sync, `CollectBalance(userId …)`.
- Infrastructure: migration + backfill `UPDATE Payments SET ReceivedByUserId = order.CashierUserId`.
- Application: `Features/Reporting/GetCashierReport/` (paged) and `GetCashierReportTotals/`, shared facts in `Reporting/Common/CashierFacts.cs`. Concat of sale/return/payment facts grouped by user in SQL, like GetStoreSales.
- Api: `GET /api/report/cashiers` and `GET /api/report/cashiers/totals` (from, to, storeId, page, pageSize).
- SharedKernel: `CashierReportRowDto`, `CashierReportTotalsDto`.
- Frontend: `reports` tab `cashiers`, `ReportsApi.cashiers/cashierTotals`, export builder, `screen-permissions` reports → also `pos.sell`.
- i18n: `reports.tabs.cashiers`, `reports.cashiers.*` (en + ar). No new error codes expected.
- Tests: integration (attribution rules, collection on another day by another user, returns by another user, voids excluded, more cashiers than one page, totals = all rows, cashier sees own row only, branch filter), RequestAccessMatrixTests row, Playwright en + ar.

## 2. English names in the Arabic products table
Moved out of this plan (Dec 19 15:18 UTC): another thread owns that fix in its own PR.

## Docs
Reports & Analytics.md, Implementation Status.md, Database Schema.md (Payments.ReceivedByUserId), Localization.md, Multi-Store & RBAC.md, docs/PMS_Unimplemented_Features.md, PMS-Project-Status.xlsx (script ROWS).
