import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, forkJoin, of, switchMap } from 'rxjs';
import { ExpensesApi } from '../../../core/api/expenses.api';
import { StoresApi } from '../../../core/api/organization.api';
import { EXPENSE_SUGGESTED_CATEGORIES, FIELD_LENGTHS, PAGE_SIZES, UI_TIMINGS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import {
  EXPENSE_FREQUENCIES, Expense, ExpenseFrequency, ExpenseTotals, RecurringExpense,
} from '../../../core/models/expense.models';
import { Store } from '../../../core/models/inventory.models';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../../shared/utils/dirty-guard';
import { ReportPagerComponent } from '../../reports/report-pager.component';
import { focusTab, tabKeyTarget } from '../../reports/tab-keys';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { addDays, firstOfMonth, firstOfYear, todayIn } from '../../../core/time/zoned-date';

type Tab = 'expenses' | 'recurring';
/** Period codes → `expenses.periods.*`. */
type Period = 'thisMonth' | 'lastMonth' | 'thisYear' | 'all';

interface ExpenseForm {
  id?: string;
  date: string;
  amount: number | null;
  category: string;
  storeId: string;
  note: string;
}

interface RecurringForm {
  id?: string;
  category: string;
  amount: number | null;
  frequency: ExpenseFrequency;
  startDate: string;
  endDate: string;
  storeId: string;
  note: string;
}

/** What a delete confirmation is about. */
type Pending = { kind: 'expense'; item: Expense } | { kind: 'recurring'; item: RecurringExpense };

/** Running costs of the business: one-off expenses and recurring ones (rent, salaries…). */
@Component({
  selector: 'app-expenses',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective, ReportPagerComponent, DialogDirective, UnsavedHintComponent, ...LOCALE_PIPES],
  templateUrl: './expenses.component.html',
  styleUrl: './expenses.component.scss'
})
export class ExpensesComponent implements OnInit {
  private api = inject(ExpensesApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private destroyRef = inject(DestroyRef);
  private zones = inject(TimeZoneService);

  readonly lengths = FIELD_LENGTHS;
  readonly frequencies = EXPENSE_FREQUENCIES;
  readonly periods: Period[] = ['thisMonth', 'lastMonth', 'thisYear', 'all'];

  readonly tabs: Tab[] = ['expenses', 'recurring'];
  /** Id of the one tab panel (its content follows the selected tab). */
  readonly panelId = 'expenses-panel';
  tab = signal<Tab>('expenses');
  stores = signal<Store[]>([]);
  categories = signal<string[]>([]);

  // ---- one-off list ----
  period = signal<Period>('thisMonth');
  storeId = '';
  search = '';
  expenses = signal<Expense[]>([]);
  /** Null until they load, and when they failed to: the cards then show a dash, never a zero. */
  totals = signal<ExpenseTotals | null>(null);
  total = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);
  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZES.expenses)));

  // ---- recurring ----
  recurring = signal<RecurringExpense[]>([]);
  recurringLoading = signal(false);
  recurringError = signal<string | null>(null);

  // ---- dialogs ----
  expenseForm: ExpenseForm | null = null;
  recurringForm: RecurringForm | null = null;
  pending = signal<Pending | null>(null);
  saving = signal(false);
  formError = signal<string | null>(null);
  /** Keeps the expense / recurring dialog open on an outside click / Escape once something was changed. */
  readonly guard = new DirtyGuard(() => [this.expenseForm, this.recurringForm]);

  /** Suggestions: categories already used, then the starter list in the user's language. */
  readonly suggestions = computed(() => {
    const starter = EXPENSE_SUGGESTED_CATEGORIES.map(key => this.transloco.translate(`expenses.suggested.${key}`));
    return [...new Set([...this.categories(), ...starter])];
  });

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.storesApi.list(true).subscribe({ next: s => this.stores.set(s) });
    this.loadCategories();

    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        const filter = { ...this.periodRange(), storeId: this.storeId || undefined, search: this.search.trim() || undefined };
        return forkJoin({ list: this.api.list({ ...filter, page }), totals: this.api.totals(filter) })
          .pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) { this.totals.set(null); return; }
      this.expenses.set(result.list.items);
      this.total.set(result.list.totalCount);
      this.page.set(result.list.page);
      this.totals.set(result.totals);
    });
    this.reload();
  }

  tabId(tab: Tab): string {
    return `expenses-tab-${tab}`;
  }

  /** Arrow keys (mirrored in RTL), Home and End move between tabs. */
  onTabKey(event: KeyboardEvent, index: number): void {
    const target = tabKeyTarget(event, index, this.tabs.length);
    if (target === null) return;
    event.preventDefault();
    if (target === index) return;
    this.setTab(this.tabs[target]);
    focusTab(this.tabId(this.tabs[target]));
  }

  setTab(tab: Tab): void {
    this.tab.set(tab);
    if (tab === 'recurring') this.loadRecurring(); else this.reload();
  }

  setPeriod(period: Period): void {
    this.period.set(period);
    this.reload();
  }

  reload(): void {
    this.load$.next(1);
  }

  /** The list failed to load: ask again for the same page. */
  retry(): void { this.load$.next(this.page()); }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.pageCount()) this.load$.next(page);
  }

  loadRecurring(): void {
    this.recurringLoading.set(true);
    this.recurringError.set(null);
    this.api.recurring().subscribe({
      next: rows => { this.recurring.set(rows); this.recurringLoading.set(false); },
      error: e => { this.recurringError.set(this.errors.message(e)); this.recurringLoading.set(false); },
    });
  }

  private loadCategories(): void {
    this.api.categories().subscribe({ next: c => this.categories.set(c) });
  }

  /** The period as calendar days (both ends included), counted from today in the business's main zone. */
  private periodRange(): { from?: string; to?: string } {
    const today = todayIn(this.zones.main());
    switch (this.period()) {
      case 'thisMonth': return { from: firstOfMonth(today), to: today };
      case 'lastMonth': return { from: firstOfMonth(today, 1), to: addDays(firstOfMonth(today), -1) };
      case 'thisYear': return { from: firstOfYear(today), to: today };
      default: return {};
    }
  }

  /** An expense date (`yyyy-MM-dd`), shown as that calendar day in every zone. */
  day(value: string): string {
    return value;
  }

  // ---- one-off form ----

  openAddExpense(): void {
    this.expenseForm = { date: todayIn(this.zones.main()), amount: null, category: '', storeId: '', note: '' };
    this.formError.set(null);
    this.guard.mark();
  }

  openEditExpense(e: Expense): void {
    this.expenseForm = { id: e.id, date: e.date, amount: e.amount, category: e.category, storeId: e.storeId ?? '', note: e.note ?? '' };
    this.formError.set(null);
    this.guard.mark();
  }

  saveExpense(): void {
    const f = this.expenseForm;
    if (!f) return;
    const problem = !f.date ? 'expenses.errors.dateRequired'
      : !f.amount || f.amount <= 0 ? 'expenses.errors.amountRequired'
      : !f.category.trim() ? 'expenses.errors.categoryRequired' : null;
    if (problem) { this.formError.set(this.transloco.translate(problem)); return; }

    const request = { date: f.date, amount: f.amount!, category: f.category.trim(), storeId: f.storeId || null, note: f.note.trim() || null };
    this.saving.set(true);
    this.formError.set(null);
    (f.id ? this.api.update(f.id, request) : this.api.create(request)).subscribe({
      next: () => { this.saving.set(false); this.expenseForm = null; this.reload(); this.loadCategories(); },
      error: e => { this.saving.set(false); this.formError.set(this.errors.message(e)); },
    });
  }

  // ---- recurring form ----

  openAddRecurring(): void {
    this.recurringForm = {
      category: '', amount: null, frequency: 'monthly', startDate: todayIn(this.zones.main()), endDate: '', storeId: '', note: '',
    };
    this.formError.set(null);
    this.guard.mark();
  }

  openEditRecurring(r: RecurringExpense): void {
    this.recurringForm = {
      id: r.id, category: r.category, amount: r.amount, frequency: r.frequency, startDate: r.startDate,
      endDate: r.endDate ?? '', storeId: r.storeId ?? '', note: r.note ?? '',
    };
    this.formError.set(null);
    this.guard.mark();
  }

  saveRecurring(): void {
    const f = this.recurringForm;
    if (!f) return;
    const problem = !f.amount || f.amount <= 0 ? 'expenses.errors.amountRequired'
      : !f.category.trim() ? 'expenses.errors.categoryRequired'
      : !f.startDate ? 'expenses.errors.startRequired'
      : f.endDate && f.endDate < f.startDate ? 'errors.EXPENSE.END_BEFORE_START' : null;
    if (problem) { this.formError.set(this.transloco.translate(problem)); return; }

    const request = {
      category: f.category.trim(), amount: f.amount!, frequency: f.frequency, startDate: f.startDate,
      endDate: f.endDate || null, storeId: f.storeId || null, note: f.note.trim() || null,
    };
    this.saving.set(true);
    this.formError.set(null);
    (f.id ? this.api.updateRecurring(f.id, request) : this.api.createRecurring(request)).subscribe({
      next: () => { this.saving.set(false); this.recurringForm = null; this.loadRecurring(); this.loadCategories(); },
      error: e => { this.saving.set(false); this.formError.set(this.errors.message(e)); },
    });
  }

  toggleActive(r: RecurringExpense): void {
    this.api.setRecurringActive(r.id, !r.isActive).subscribe({
      next: () => this.loadRecurring(),
      error: e => this.recurringError.set(this.errors.message(e)),
    });
  }

  // ---- delete ----

  confirmDelete(pending: Pending): void {
    this.formError.set(null);
    this.pending.set(pending);
  }

  delete(): void {
    const p = this.pending();
    if (!p) return;
    this.saving.set(true);
    const call = p.kind === 'expense' ? this.api.delete(p.item.id) : this.api.deleteRecurring(p.item.id);
    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.pending.set(null);
        if (p.kind === 'expense') this.reload(); else this.loadRecurring();
      },
      error: e => { this.saving.set(false); this.formError.set(this.errors.message(e)); },
    });
  }

  /** Backdrop click or Escape on the expense / recurring form: closes unless there are unsaved changes. */
  dismissForm(): void { this.guard.dismiss(() => this.closeDialogs()); }

  closeDialogs(): void {
    this.expenseForm = null;
    this.recurringForm = null;
    this.pending.set(null);
    this.formError.set(null);
  }
}
