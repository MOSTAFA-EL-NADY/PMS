import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { PromotionsApi } from '../../core/api/promotions.api';
import { PAGE_SIZES, UI_TIMINGS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { PROMOTION_STATUSES, Promotion, PromotionStatusCode, PromotionTotals } from '../../core/models/pricing.models';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { PromotionFormComponent, lastDay } from './promotion-form/promotion-form.component';

type StatusFilter = 'all' | PromotionStatusCode;

/** Expired is neutral (nothing to fix), switched off is a warning — the KPI borders use the same colours. */
const STATUS_BADGE: Record<PromotionStatusCode, string> = {
  active: 'badge-success', scheduled: 'badge-info', expired: 'badge-muted', inactive: 'badge-warning',
};
const STATUS_COLOR: Record<PromotionStatusCode, string> = {
  active: 'var(--color-success)', scheduled: 'var(--color-info)', expired: 'var(--text-muted)', inactive: 'var(--color-warning)',
};

/**
 * Promotions the POS applies by itself: a percentage or an amount off, or buy X get Y, on everything,
 * some categories or some products, for a period. Switched off rather than deleted, so past sales
 * keep pointing at them.
 */
@Component({
  selector: 'app-pricing',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective, PromotionFormComponent, ...LOCALE_PIPES],
  templateUrl: './pricing.component.html',
  styleUrl: './pricing.component.scss'
})
export class PricingComponent implements OnInit {
  private api = inject(PromotionsApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);

  readonly statuses: StatusFilter[] = ['all', ...PROMOTION_STATUSES];
  readonly kpis = PROMOTION_STATUSES;
  readonly badge = STATUS_BADGE;
  readonly color = STATUS_COLOR;
  readonly lastDay = lastDay;

  promotions = signal<Promotion[]>([]);
  totals = signal<PromotionTotals | null>(null);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);
  toggling = signal<string | null>(null);

  search = '';
  status: StatusFilter = 'all';

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.promotions)));

  /** The promotion being edited; `null` = adding; `undefined` = dialog closed. */
  editing = signal<Promotion | null | undefined>(undefined);

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        return this.api.list({
          search: this.search.trim() || undefined,
          status: this.status === 'all' ? undefined : this.status,
          page,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      this.promotions.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    });
    this.reload();
    this.loadTotals();
  }

  reload(): void { this.load$.next(1); }

  setStatus(status: StatusFilter): void { this.status = status; this.reload(); }

  /** The list failed to load: ask again for the same page. */
  retry(): void { this.load$.next(this.page()); }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  /** Null (a dash) until the counts load, never a zero. */
  count(status: PromotionStatusCode): number | null {
    const totals = this.totals();
    return totals && (totals[status] ?? 0);
  }

  openAdd(): void { this.editing.set(null); }
  openEdit(p: Promotion): void { this.editing.set(p); }
  closeForm(): void { this.editing.set(undefined); }

  saved(): void {
    this.closeForm();
    this.load$.next(this.page());
    this.loadTotals();
  }

  toggleActive(p: Promotion): void {
    this.toggling.set(p.id);
    this.error.set(null);
    this.api.setActive(p.id, !p.isActive).subscribe({
      next: updated => {
        this.toggling.set(null);
        this.promotions.update(list => list.map(x => (x.id === updated.id ? updated : x)));
        this.loadTotals();
      },
      error: e => { this.toggling.set(null); this.error.set(this.errors.message(e)); },
    });
  }

  /** Categories or products the promotion covers (names are data, shown as typed). */
  targets(p: Promotion) {
    return p.scope === 'categories' ? p.categories : p.scope === 'products' ? p.products : [];
  }

  private loadTotals(): void {
    this.api.totals().subscribe({ next: t => this.totals.set(t), error: () => this.totals.set(null) });
  }
}
