// Mirrors PMS.SharedKernel.Dtos.ExpenseDtos. Dates are calendar days (yyyy-MM-dd); category and
// note are user text in any language; frequency is a code (labels `expenses.frequency.*`).

export const EXPENSE_FREQUENCIES = ['weekly', 'monthly', 'quarterly', 'yearly'] as const;
export type ExpenseFrequency = typeof EXPENSE_FREQUENCIES[number];

export interface Expense {
  id: string;
  date: string;
  amount: number;
  category: string;
  /** Null = the whole business (all stores). */
  storeId: string | null;
  store: string | null;
  note: string | null;
  /** Set when a recurring expense created it. */
  recurringExpenseId: string | null;
}

export interface SaveExpenseRequest {
  date: string;
  amount: number;
  category: string;
  storeId?: string | null;
  note?: string | null;
}

export interface ExpenseTotals {
  count: number;
  amount: number;
}

export interface ExpenseFilter {
  from?: string;
  to?: string;
  storeId?: string;
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface RecurringExpense {
  id: string;
  category: string;
  amount: number;
  storeId: string | null;
  store: string | null;
  note: string | null;
  frequency: ExpenseFrequency;
  startDate: string;
  endDate: string | null;
  isActive: boolean;
  /** Null when ended or paused. */
  nextDueDate: string | null;
}

export interface SaveRecurringExpenseRequest {
  category: string;
  amount: number;
  storeId?: string | null;
  note?: string | null;
  frequency: ExpenseFrequency;
  startDate: string;
  endDate?: string | null;
}

// ---- profit & loss ----

export interface ExpenseCategoryTotal {
  category: string;
  amount: number;
}

export interface ProfitTotals {
  /** Discounts given on the period's sales (already off net sales). */
  discounts: number;
  netSales: number;
  costOfGoods: number;
  grossProfit: number;
  grossMarginPercent: number | null;
  expenses: number;
  expensesByCategory: ExpenseCategoryTotal[];
  netProfit: number;
  netMarginPercent: number | null;
}

export interface ProfitChanges {
  netSales: number | null;
  grossProfit: number | null;
  expenses: number | null;
  netProfit: number | null;
}

export interface ProfitReport {
  from: string;
  to: string;
  current: ProfitTotals;
  previous: ProfitTotals;
  /** Percent change on the previous period, from the server; null when the previous value was 0. */
  changes: ProfitChanges;
  hasEstimatedCost: boolean;
  /** A store is selected: only its own expenses count. */
  storeExpensesOnly: boolean;
}
