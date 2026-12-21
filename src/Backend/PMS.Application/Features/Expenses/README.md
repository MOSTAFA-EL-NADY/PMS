# Expenses

The running costs of the business: rent, salaries, utilities and the like. They are entered as one-off expenses or as recurring templates (weekly, monthly, quarterly, yearly). Stock purchases are not expenses: they reach profit as cost of goods sold. Each expense is a calendar day (`DateOnly`) and belongs to one store or to the whole business (`StoreId` null). A recurring template turns each due date into an ordinary `Expense` row, once. There is no background job: the catch-up (`GenerateDueExpenses`) runs before the expense list, the totals, the recurring list and the profit report are read. The profit report (Reporting) subtracts expenses from gross profit.

## Endpoints

Controller: `Api/Controllers/ExpensesController.cs` (`api/expenses`). Dates are `yyyy-MM-dd`, and both ends of a filter are included.

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/expenses?from&to&storeId&category&search&page&pageSize` | `GenerateDueExpensesCommand`, then `GetExpensesQuery` | `expenses.manage` | `PagedResult<ExpenseDto>`, newest first |
| GET | `/api/expenses/totals?from&to&storeId&category&search` | `GenerateDueExpensesCommand`, then `GetExpenseTotalsQuery` | `expenses.manage` | `ExpenseTotalsDto` (`Count`, `Amount`) |
| GET | `/api/expenses/categories?page&pageSize` | `GetExpenseCategoriesQuery` | `expenses.manage` | `PagedResult<string>`, A to Z |
| POST | `/api/expenses` | `CreateExpenseCommand` (`SaveExpenseRequest`) | `expenses.manage` | `ExpenseDto` |
| PUT | `/api/expenses/{id}` | `UpdateExpenseCommand` | `expenses.manage` | `ExpenseDto` |
| DELETE | `/api/expenses/{id}` | `DeleteExpenseCommand` | `expenses.manage` | `true` |
| GET | `/api/expenses/recurring?page&pageSize` | `GenerateDueExpensesCommand`, then `GetRecurringExpensesQuery` | `expenses.manage` | `PagedResult<RecurringExpenseDto>`, active first, then by category |
| POST | `/api/expenses/recurring` | `CreateRecurringExpenseCommand` (`SaveRecurringExpenseRequest`) | `expenses.manage` | `RecurringExpenseDto` |
| PUT | `/api/expenses/recurring/{id}` | `UpdateRecurringExpenseCommand` | `expenses.manage` | `RecurringExpenseDto` |
| PUT | `/api/expenses/recurring/{id}/active` | `SetRecurringExpenseActiveCommand` | `expenses.manage` | `RecurringExpenseDto` |
| DELETE | `/api/expenses/recurring/{id}` | `DeleteRecurringExpenseCommand` | `expenses.manage` | `true` |
| (internal) | also sent by `GET /api/report/profit` and by `CreateRecurringExpense` | `GenerateDueExpensesCommand` | `expenses.manage` or `reports.profit` | number of expenses created |

## Use cases

- `GetExpenses` — filtered by `ExpenseFilters.Apply` and ordered by date desc, created desc, id. With a `storeId`, business-wide expenses are left out. `category` is an exact match after normalizing (the `"All"` sentinel means no filter). `search` is a case-insensitive substring of the category or note.
- `GetExpenseTotals` — count and sum over the same filters, over all matching rows, in SQL.
- `GetExpenseCategories` — the distinct categories of expenses ∪ recurring expenses (the form's suggestions).
- `CreateExpense` / `UpdateExpense` — check that the store belongs to the tenant (inactive stores are allowed), then save. Editing an expense a template created changes that one date only.
- `DeleteExpense` — hard delete. Deleting one a template created skips that date for good, because the template has already passed it (`LastGeneratedOn`).
- `CreateRecurringExpense` — saves the template, then runs the catch-up, so a start date in the past creates the dates already due straight away. This is two saves, not one transaction.
- `UpdateRecurringExpense` — changes the template. Expenses already created stay as they are; only dates after `LastGeneratedOn` follow the new values.
- `SetRecurringExpenseActive` — pause or resume. Resuming sets `LastGeneratedOn` to yesterday in the branch's zone, so dates that fell while it was paused are skipped and not charged retroactively.
- `DeleteRecurringExpense` — unlinks the expenses it created (`RecurringExpenseId = null`) and deletes the template in one `SaveChanges`, so in one transaction. The expenses stay.
- `GenerateDueExpenses` — for every active template, adds an `Expense` for each due date up to today and moves `LastGeneratedOn` to the last one. "Today" is the branch's calendar day (`IBusinessTimeZones.ForStoreAsync`), or the tenant's main zone for a business-wide template. One `SaveChanges`. If another request caught up at the same moment, the unique index refuses the duplicate, the changes are discarded and 0 is returned: the other request's rows win.

## Tables

| Entity | Table | Notes |
|---|---|---|
| `Expense` | `Expenses` | Check `Amount > 0`. Optional composite FKs `(TenantID, StoreId)` → Stores and `(TenantID, RecurringExpenseId)` → RecurringExpenses, both Restrict (a composite SetNull would null `TenantID`, so the delete unlinks by hand). Indexes `(TenantID, Date DESC)`, `(TenantID, StoreId)`; **unique** `(TenantID, RecurringExpenseId, Date)` where `RecurringExpenseId` is not null, so one row per due date however often the catch-up runs. |
| `RecurringExpense` | `RecurringExpenses` | Checks `Amount > 0` and `EndDate IS NULL OR EndDate >= StartDate`. FK `(TenantID, StoreId)` → Stores (Restrict). Indexes `(TenantID, IsActive)`, `(TenantID, StoreId)`. `Frequency` is an int enum. |
| `Store` | `Stores` | Read: existence check, name, and `TimeZone` for "today". |

Configuration: `Infrastructure/Persistence/Configurations/ExpenseConfigurations.cs`. Amounts are `numeric(18,2)` (`DecimalPrecision.AmountDigits` / `MoneyScale`).

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Amount > 0 | `VALIDATION.GREATER_THAN` | Validator (`ExpenseRules.ValidateCommon`); DB check too |
| Category required, max `FieldLengths.ExpenseCategory`; note max `FieldLengths.ExpenseNote` | `VALIDATION.REQUIRED` / `VALIDATION.MAX_LENGTH` | Validator |
| An expense has a date; a recurring one has a start date | `VALIDATION.REQUIRED` | Validator |
| Frequency is one of `weekly`, `monthly`, `quarterly`, `yearly`, any case; numbers are refused (param `frequency`) | `EXPENSE.INVALID_FREQUENCY` | Validator (`ExpenseRules.ValidateRecurring`) |
| A recurring expense can't end before it starts | `EXPENSE.END_BEFORE_START` | Validator; DB check too |
| List and totals filters: `to ≥ from`; search max `FieldLengths.SearchTerm`; category max length | `VALIDATION.GREATER_THAN_OR_EQUAL` / `VALIDATION.MAX_LENGTH` | Validator |
| Paging: page ≥ 1, pageSize 1–200 | `VALIDATION.*` | `PagedQueryValidator` |
| The store must be one of the tenant's stores (`Guid.Empty` = none) | `STORE.NOT_FOUND` (404) | Handler (`EnsureStoreAsync`) |
| The expense must exist | `EXPENSE.NOT_FOUND` (404) | Handler |
| The recurring expense must exist | `EXPENSE.RECURRING_NOT_FOUND` (404) | Handler |

Other rules:
- Amounts are rounded to 2 decimals on save (`MoneyMath.Round`). Category is trimmed with inner whitespace collapsed, so `"Rent "` and `"Rent"` are one category. An empty note is stored as null.
- Category and note are user text in any language. They are never translated; the frequency code is (`expenses.frequency.*`).
- One catch-up creates at most `RecurringExpense.MaxOccurrencesPerCatchUp` (1,000) dates per template.
- **Coded, not 500** (2026-12-21): an amount above `DecimalPrecision.MaxMoney` (the `numeric(18,2)` column) is 400 `VALIDATION.LESS_THAN_OR_EQUAL`; moving an expense a recurring expense created onto a date that recurring expense already has is 400 `EXPENSE.RECURRING_DATE_TAKEN` (param `date`, handler).

## Calculations

| Figure | Formula |
|---|---|
| n-th due date | Always counted from `StartDate`, so month ends don't drift: weekly `+7n days`, monthly `+n months`, quarterly `+3n months`, yearly `+n years`. A monthly one on the 31st falls on the last day of shorter months. |
| Due dates of a catch-up | every occurrence `d` with `d ≤ min(EndDate, today)` and `d > LastGeneratedOn`. None while paused. |
| `NextDueDate` | the first occurrence after `LastGeneratedOn` and `≥ today`, or null once it is past `EndDate` or while paused |
| Totals | `Count` = number of matching expenses; `Amount` = Σ `Amount` of matching expenses, over all rows, not the page |
| In the profit report (Reporting) | expenses dated in `[first local day, day after last)` of the period, in the branch's zone (main zone for all branches); with a store, only that store's own expenses. Shown per category and as a total; **net profit = gross profit − expenses**. |

## Related

- User guide: `docs/user-guide/en/14-expenses.md`, `docs/user-guide/en/13-reports.md` (Profit tab), `docs/user-guide/en/flows/10-end-of-day.md`
- Vault: `PMS_Memory/03 Features/Expenses.md`
- Plans: `docs/rbac-plan.md` (`expenses.manage` is Admin only by default)
- Shared code: `Common/ExpenseRules.cs` (`StoreOrNull` is also used by Reporting), `Common/ExpenseFilters.cs`; domain `Expense`, `RecurringExpense`, `ExpenseFrequency`; `Common/Time/IBusinessTimeZones`
