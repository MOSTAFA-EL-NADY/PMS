import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  Expense, ExpenseFilter, ExpenseTotals, RecurringExpense, SaveExpenseRequest, SaveRecurringExpenseRequest,
} from '../models/expense.models';
import { PAGE_SIZES } from '../config/app-constants';

/** Running costs of the business, one-off and recurring. Reading turns due recurring dates into expenses. */
@Injectable({ providedIn: 'root' })
export class ExpensesApi {
  private api = inject(ApiService);

  /** Expenses, newest first. */
  list(filter: ExpenseFilter = {}): Observable<PagedResult<Expense>> {
    return this.api.get<PagedResult<Expense>>('expenses', {
      ...filter, page: filter.page ?? 1, pageSize: filter.pageSize ?? PAGE_SIZES.expenses,
    });
  }

  totals(filter: Omit<ExpenseFilter, 'page' | 'pageSize'> = {}): Observable<ExpenseTotals> {
    return this.api.get<ExpenseTotals>('expenses/totals', { ...filter });
  }

  /** Categories already used, A–Z — suggestions for the form. */
  categories(): Observable<string[]> {
    return this.api.getAll<string>('expenses/categories');
  }

  create(request: SaveExpenseRequest): Observable<Expense> {
    return this.api.post<Expense>('expenses', request);
  }

  update(id: string, request: SaveExpenseRequest): Observable<Expense> {
    return this.api.put<Expense>(`expenses/${id}`, request);
  }

  delete(id: string): Observable<boolean> {
    return this.api.delete<boolean>(`expenses/${id}`);
  }

  // ---- recurring ----

  recurring(): Observable<RecurringExpense[]> {
    return this.api.getAll<RecurringExpense>('expenses/recurring');
  }

  createRecurring(request: SaveRecurringExpenseRequest): Observable<RecurringExpense> {
    return this.api.post<RecurringExpense>('expenses/recurring', request);
  }

  updateRecurring(id: string, request: SaveRecurringExpenseRequest): Observable<RecurringExpense> {
    return this.api.put<RecurringExpense>(`expenses/recurring/${id}`, request);
  }

  setRecurringActive(id: string, isActive: boolean): Observable<RecurringExpense> {
    return this.api.put<RecurringExpense>(`expenses/recurring/${id}/active`, { isActive });
  }

  deleteRecurring(id: string): Observable<boolean> {
    return this.api.delete<boolean>(`expenses/recurring/${id}`);
  }
}
