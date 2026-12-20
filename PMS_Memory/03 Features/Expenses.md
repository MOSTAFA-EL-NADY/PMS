---
tags: [feature, expenses, reports, profit]
status: done
---

# Expenses

**Status: 🟢 built (2026-11-21, branch `feature/reports-dashboard`).** Admins record the running costs of the business — one-off or recurring — and the **Profit** tab on `/reports` turns gross profit into **net profit**. Kept deliberately simple (user request): no category table, no background job, no input-VAT tracking. No permission check yet (RBAC planned last).

## Rules
- **Stock purchases are not expenses.** They become inventory and reach profit as cost of goods sold when sold; counting them again would subtract them twice.
- **Categories are plain text** (any language, trimmed, inner spaces collapsed). The form suggests categories already used plus a starter list in the user's language (`expenses.suggested.*`: rent, salaries, utilities, marketing, maintenance, delivery, bank fees, other).
- An expense belongs to **one store or the whole business** (`StoreId` null). Viewing one store's profit counts **only that store's own expenses**; business-wide ones are left out (not split) and the report says so (`storeExpensesOnly`).
- **Recurring expenses** (weekly / monthly / every 3 months / yearly, start date, optional end date) create a real `Expense` on each due date:
  - created **on read** — before the expense list, its totals, the recurring list and the profit report (`GenerateDueExpensesCommand`), and right after a recurring expense is created; no background job;
  - each date once: unique `(TenantID, RecurringExpenseId, Date)`; a concurrent catch-up that loses the race is discarded;
  - due dates are counted from the start date each time, so a monthly one on the 31st falls on the last day of shorter months without drifting;
  - editing the template changes **future** dates only (`LastGeneratedOn` marks what was created);
  - **pausing** skips the dates that fall while paused (resuming does not back-fill);
  - deleting it keeps the expenses it created, unlinked (Restrict FK + explicit unlink: a composite SetNull would null TenantID);
  - a created expense is ordinary — edit or delete it (a deleted occurrence is not created again).
- "Today" for due dates is the date in the expense's **branch's time zone**, or the business's main zone when it has no branch (`ExpenseRules.Today`, since 2026-12-20; it was the UTC date before). The screen's date defaults and "this month / last month / this year" use the main zone.
- Net profit = net sales − cost of goods − expenses; net margin = net profit / net sales (null without sales). Expense days in the profit report are counted in the branch's zone (the main zone for all branches), like the trend.

## Endpoints (`ExpensesController`, `api/expenses`)
| Endpoint | |
|---|---|
| `GET /api/expenses?from&to&storeId&category&search` (paged) | newest first; dates are calendar days, both ends included |
| `GET /api/expenses/totals` | count + amount for the same filters |
| `GET /api/expenses/categories` (paged) | distinct categories used, A–Z |
| `POST` / `PUT /{id}` / `DELETE /{id}` | one-off expense |
| `GET /api/expenses/recurring` (paged) | active first, with next due date |
| `POST /recurring` / `PUT /recurring/{id}` / `PUT /recurring/{id}/active` / `DELETE /recurring/{id}` | recurring expense |
| `GET /api/report/profit?from&to&storeId` | current + previous: net sales, cost of goods, gross profit & margin, expenses (total + by category), net profit & margin |

Errors: `EXPENSE.NOT_FOUND`, `EXPENSE.RECURRING_NOT_FOUND`, `EXPENSE.INVALID_FREQUENCY` (param `frequency`), `EXPENSE.END_BEFORE_START`; `STORE.NOT_FOUND`; amount > 0 / category required → `VALIDATION.*`.

## Tables (migration `AddExpenses`)
- `Expenses` — Id, TenantID, Date (`date`), Amount `numeric(18,2)` (CHECK > 0), Category (100), StoreId? (composite FK), Note (500), RecurringExpenseId? (composite FK, Restrict). Indexes `(TenantID, Date DESC)`, `(TenantID, StoreId)`, unique filtered `(TenantID, RecurringExpenseId, Date)`.
- `RecurringExpenses` — Id, TenantID, Category, Amount (CHECK > 0), StoreId?, Note, Frequency (int), StartDate, EndDate? (CHECK ≥ StartDate), IsActive, LastGeneratedOn?.

## Frontend
- `/expenses` (sidebar → Management): tabs **Expenses** (period pills this month / last month / this year / all, store filter, search, total + count, table, add/edit dialog, delete confirmation) and **Recurring** (table with frequency, next due, status; add/edit, pause/resume, delete).
- `/reports` → **Profit** tab: cards (net sales, gross profit + margin, expenses, net profit + net margin, change vs previous period) and a P&L statement (net sales − cost of goods = gross profit − expenses by category = net profit), store-only and estimated-cost notes; Excel/PDF export (`buildProfitExport`).
- Code: `core/api/expenses.api.ts`, `core/models/expense.models.ts`, `features/management/expenses/`.

## Localization
Namespaces `expenses.*`, `reports.profit.*`, `nav.expenses`, `reports.tabs.profit`, `errors.EXPENSE.*` (en + ar). Categories and notes are data; frequencies are codes; RTL-safe; fits a 258 px pane.

## Tests
- Unit `RecurringExpenseTests` (month ends, frequencies, catch-up, end date, pause/resume, next due).
- Integration `ExpensesTests` (5): CRUD + filters + Arabic, coded errors, recurring catch-up once (also concurrently) / future-only edits / pause / delete keeps history, profit math + store-only expenses + tenant isolation, expense days in the branch's / main zone, recurring expenses due on their branch's day.
- e2e: features spec Arabic walkthrough (expenses, recurring, pause/resume, profit tab, store-only); localization audit (screens, dialogs, profit tab in en + ar); heavy spec profit check against the oracle + Excel export; export unit test for the P&L builder.

## Related
[[Reports & Analytics]] · [[Purchasing & Suppliers]] · [[Database Schema]] · [[Localization]] · [[Implementation Status]]
