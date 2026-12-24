import { ReportPagerComponent } from '../reports/report-pager.component';
import { SortHeaderComponent } from '../../shared/components/sort-header/sort-header.component';
import { injectListUrl } from '../../core/url/list-url';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { CustomersApi } from '../../core/api/customers.api';
import { PAGE_SIZES, UI_TIMINGS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { CUSTOMER_TIERS, Customer, CustomerTierCode, CustomerTotals, TIER_BADGE } from '../../core/models/customer.models';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { initialsOf } from '../../shared/utils/initials';
import { CustomerFormComponent } from './customer-form/customer-form.component';

type StatusFilter = 'all' | 'active' | 'inactive';
type TierFilter = 'all' | CustomerTierCode;

/** Customer register: who buys, what they spent and the points they hold. Deactivated, never deleted. */
@Component({
  selector: 'app-customers',
  standalone: true,
  imports: [LoadErrorComponent, SortHeaderComponent, ReportPagerComponent, FormsModule, RouterLink, TranslocoDirective, CustomerFormComponent, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './customers.component.html',
  styleUrl: './customers.component.scss'
})
export class CustomersComponent implements OnInit {
  private api = inject(CustomersApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);
  private url = injectListUrl();
  /** The list's order: a column's code, "-" first for descending, '' = the list's own (UX-02). */
  readonly sort = signal('');

  readonly statuses: StatusFilter[] = ['all', 'active', 'inactive'];
  readonly tiers: TierFilter[] = ['all', ...CUSTOMER_TIERS];
  readonly tierBadge = TIER_BADGE;

  customers = signal<Customer[]>([]);
  totals = signal<CustomerTotals | null>(null);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);

  search = '';
  status: StatusFilter = 'active';
  tier: TierFilter = 'all';

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.customers)));

  /** The customer being edited; `null` = adding; `undefined` = dialog closed. */
  editing = signal<Customer | null | undefined>(undefined);
  toggling = signal<string | null>(null);
  /** The customer waiting for "Deactivate" to be confirmed. */
  confirmingDeactivate = signal<Customer | null>(null);

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.sort.set(this.url.sort(['name', 'orders', 'spent', 'points', 'lastPurchase']));
    this.search = this.url.text('search');
    this.status = this.url.oneOf('status', this.statuses, this.status);
    this.tier = this.url.oneOf('tier', this.tiers, this.tier);
    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        this.url.write({
          search: this.search.trim(), status: this.status === 'active' ? null : this.status, tier: this.tier === 'all' ? null : this.tier, sort: this.sort(), page,
        });
        return this.api.list({
          search: this.search.trim() || undefined,
          isActive: this.status === 'all' ? undefined : this.status === 'active',
          tier: this.tier === 'all' ? undefined : this.tier,
          sort: this.sort() || undefined,
          page,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      // The last row of a later page left the filter (e.g. deactivated under "Active"): step back a page.
      if (!result.items.length && result.page > 1) { this.load$.next(result.page - 1); return; }
      this.customers.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    });
    this.load$.next(this.url.page());
    this.loadTotals();
  }

  reload(): void { this.load$.next(1); }

  private loadTotals(): void {
    this.api.totals().subscribe({ next: t => this.totals.set(t), error: () => this.totals.set(null) });
  }

  /** A column header was clicked: the server sorts every row, so the list starts again from page 1. */
  setSort(sort: string): void { this.sort.set(sort); this.reload(); }

  setStatus(status: StatusFilter): void { this.status = status; this.reload(); }
  setTier(tier: TierFilter): void { this.tier = tier; this.reload(); }

  /** The list failed to load: ask again for the same page. */
  retry(): void { this.load$.next(this.page()); }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  openAdd(): void { this.editing.set(null); }
  openEdit(c: Customer): void { this.editing.set(c); }
  closeForm(): void { this.editing.set(undefined); }

  saved(): void {
    this.closeForm();
    this.load$.next(this.page());
    this.loadTotals();
  }

  /** Deactivating asks first (the customer drops out of the POS); activating doesn't. */
  toggleActive(c: Customer): void {
    if (c.isActive) { this.confirmingDeactivate.set(c); return; }
    this.setActive(c);
  }

  confirmDeactivate(): void {
    const c = this.confirmingDeactivate();
    this.confirmingDeactivate.set(null);
    if (c) this.setActive(c);
  }

  private setActive(c: Customer): void {
    this.toggling.set(c.id);
    this.error.set(null);
    this.api.setActive(c.id, !c.isActive).subscribe({
      next: () => {
        this.toggling.set(null);
        // Reload rather than patch the row: under the Active/Inactive filter it has to leave the list.
        this.load$.next(this.page());
        this.loadTotals();
      },
      error: e => { this.toggling.set(null); this.error.set(this.errors.message(e)); },
    });
  }

  readonly initials = initialsOf;
}
