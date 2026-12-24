import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, forkJoin, of, switchMap } from 'rxjs';
import { StoresApi } from '../../core/api/organization.api';
import { ReturnsApi } from '../../core/api/returns.api';
import { PAGE_SIZES, SALES_PERIOD_DAYS, UI_TIMINGS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { Store } from '../../core/models/inventory.models';
import { ReturnSummary, ReturnTotals, SalesReturn } from '../../core/models/return.models';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { TimeZoneService } from '../../core/time/time-zone.service';
import { addDays, startOfDayIn, todayIn } from '../../core/time/zoned-date';
import { ReturnSlipComponent } from './return-slip/return-slip.component';
import { ReturnWizardComponent } from './return-wizard/return-wizard.component';

type Period = 'today' | 'week' | 'month' | 'all';

/** Returns: what came back and what was refunded; the "New return" wizard starts one. */
@Component({
  selector: 'app-returns',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective, ReturnWizardComponent, ReturnSlipComponent, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './returns.component.html',
  styleUrl: './returns.component.scss'
})
export class ReturnsComponent implements OnInit {
  private returnsApi = inject(ReturnsApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);
  /** Public: each row shows its time in its own branch's zone. */
  readonly zones = inject(TimeZoneService);

  @ViewChild(ReturnSlipComponent) private slip?: ReturnSlipComponent;

  readonly periods: Period[] = ['today', 'week', 'month', 'all'];

  stores = signal<Store[]>([]);
  returns = signal<ReturnSummary[]>([]);
  /** Null until they load, and when they failed to: the cards then show a dash, never a zero. */
  totals = signal<ReturnTotals | null>(null);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);

  search = '';
  storeId = '';
  period = signal<Period>('today');

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.returns)));

  wizardOpen = signal(false);

  // ---- detail ----
  selected = signal<SalesReturn | null>(null);
  detailLoading = signal(false);
  detailError = signal<string | null>(null);
  /** The return the detail dialog is showing (or loading), for "Try again". */
  private detailRow: ReturnSummary | null = null;

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.storesApi.list(true).subscribe({ next: stores => this.stores.set(stores) });

    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        const filter = {
          storeId: this.storeId || undefined,
          from: this.periodStart(),
          search: this.search.trim() || undefined,
        };
        return forkJoin({
          list: this.returnsApi.list({ ...filter, page }),
          totals: this.returnsApi.totals(filter),
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) { this.totals.set(null); return; }
      this.returns.set(result.list.items);
      this.totalCount.set(result.list.totalCount);
      this.page.set(result.list.page);
      this.totals.set(result.totals);
    });

    this.reload();
  }

  setPeriod(period: Period): void {
    this.period.set(period);
    this.reload();
  }

  /** Any filter change starts again from page 1. */
  reload(): void {
    this.load$.next(1);
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  /** The list failed to load: ask again for the same page. */
  retry(): void {
    this.load$.next(this.page());
  }

  openWizard(): void {
    this.wizardOpen.set(true);
  }

  closeWizard(): void {
    this.wizardOpen.set(false);
  }

  /** A return was just recorded: show it in the list (today is where it lands). */
  onReturned(): void {
    this.reload();
  }

  open(row: ReturnSummary): void {
    this.detailRow = row;
    this.selected.set(null);
    this.detailError.set(null);
    this.detailLoading.set(true);
    this.returnsApi.get(row.id).subscribe({
      next: r => { this.selected.set(r); this.detailLoading.set(false); },
      error: e => { this.detailError.set(this.errors.message(e)); this.detailLoading.set(false); },
    });
  }

  /** The return failed to load: ask again. */
  retryDetail(): void {
    if (this.detailRow) this.open(this.detailRow);
  }

  closeDetail(): void {
    this.selected.set(null);
    this.detailError.set(null);
    this.detailLoading.set(false);
  }

  get detailOpen(): boolean {
    return this.detailLoading() || !!this.selected() || !!this.detailError();
  }

  print(): void {
    this.slip?.print();
  }

  /**
   * Start of the selected period: midnight in the chosen branch's zone (the main zone for all
   * branches), sent as a UTC instant.
   */
  private periodStart(): string | undefined {
    const period = this.period();
    if (period === 'all') return undefined;
    const zone = this.zones.forStore(this.storeId);
    return startOfDayIn(addDays(todayIn(zone), -(SALES_PERIOD_DAYS[period] - 1)), zone).toISOString();
  }
}
