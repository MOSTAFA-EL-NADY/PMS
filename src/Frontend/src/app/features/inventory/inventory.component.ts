import { SortHeaderComponent } from '../../shared/components/sort-header/sort-header.component';
import { injectListUrl } from '../../core/url/list-url';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, signal, inject } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { NEVER, Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../shared/utils/dirty-guard';
import { ALL_FILTER, FIELD_LENGTHS, PAGE_SIZES, UI_TIMINGS } from '../../core/config/app-constants';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { InventoryApi } from '../../core/api/inventory.api';
import { CategoriesApi } from '../../core/api/catalog.api';
import { StoresApi } from '../../core/api/organization.api';
import { InventoryItem, InventoryOverview, StockableVariant, StockTransfer, Store, positionKey } from '../../core/models/inventory.models';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { NumberStepperComponent } from '../../shared/components/number-stepper/number-stepper.component';
import { ReportPagerComponent } from '../reports/report-pager.component';
import { InventoryOverviewComponent } from './overview/inventory-overview.component';


@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [LoadErrorComponent, SortHeaderComponent, NumberStepperComponent, ReportPagerComponent, InventoryOverviewComponent, FormsModule, ...LOCALE_PIPES, TranslocoDirective, DialogDirective, UnsavedHintComponent],
  templateUrl: './inventory.component.html',
  styleUrl: './inventory.component.scss'
})
export class InventoryComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private auth = inject(AuthService);
  /** Changing stock depends on the role (a cashier only looks); the API checks too. */
  readonly canAdjust = this.auth.can('inventory.adjust');
  readonly canTransfer = this.auth.can('inventory.transfer');
  private transloco = inject(TranslocoService);
  private url = injectListUrl();
  /** The list's order: a column's code, "-" first for descending, '' = the list's own (UX-02). */
  readonly sort = signal('');
  private destroyRef = inject(DestroyRef);

  readonly allFilter = ALL_FILTER;
  readonly lengths = FIELD_LENGTHS;
  /** Status tabs: everything, then each `inventory.status.*` code. */
  readonly statusFilters = [ALL_FILTER, 'in-stock', 'low', 'out'] as const;

  searchQuery = '';
  statusFilter: string = ALL_FILTER;
  categoryFilter: string = ALL_FILTER;
  /** Branch the whole page shows ('' = every branch): the numbers and the table follow it. */
  storeFilter = '';

  /** The current page of the table. Counts and totals never come from it: see `overview`. */
  items = signal<InventoryItem[]>([]);
  page = signal(1);
  total = signal(0);
  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZES.inventory)));

  /** Server totals over every stock row in scope (`GET /api/inventory/overview`). */
  overview = signal<InventoryOverview | null>(null);
  overviewLoading = signal(false);
  overviewError = signal<string | null>(null);

  /** Every branch, inactive included: the branch picker can show stock still held at a closed one. */
  allStores = signal<Store[]>([]);
  /** Active branches: where stock can be added or transferred to (as before). */
  readonly stores = computed(() => this.allStores().filter(s => s.isActive));
  categoryNames = signal<string[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);

  /**
   * The Adjust / Transfer dialogs' item list: a server search over every item in the page's branch
   * scope, not the table's page. The item the dialog was opened on stays in it.
   */
  pickerQuery = '';
  pickerItems = signal<InventoryItem[]>([]);
  pickerLoading = signal(false);
  private picker$ = new Subject<string>();
  /** Which dialog the picker serves, so a result fills the right default. */
  private pickerFor: 'adjust' | 'transfer' = 'adjust';

  // Adjust modal
  adjustOpen = signal(false);
  adjustItemId = '';
  adjustDirection: 'add' | 'remove' = 'add';
  adjustQuantity = 1;
  adjustReason = '';

  // Transfer modal
  transferOpen = signal(false);
  transferItemId = '';
  transferQuantity = 1;
  transferDestStoreId = '';
  transferNotes = '';

  // Reorder-point modal
  reorderOpen = signal(false);
  reorderItemId = '';
  reorderValue = 0;

  // Transfer-history modal
  historyOpen = signal(false);
  historyStoreId = '';
  history = signal<StockTransfer[]>([]);
  historyLoading = signal(false);
  historyError = signal<string | null>(null);
  expandedTransferId = signal<string | null>(null);

  // Add-item-to-stock modal
  addOpen = signal(false);
  addStoreId = '';
  addVariantId = '';
  addQuantity = 1;
  addReason = '';
  /** The Add item search: items not stocked at the branch yet, found on the server (one page). */
  addQuery = '';
  stockable = signal<StockableVariant[]>([]);
  stockableLoading = signal(false);
  private stockable$ = new Subject<void>();

  saving = signal(false);
  modalError = signal<string | null>(null);
  /** Keeps the add / adjust / transfer dialog open on an outside click / Escape once something was changed (one is open at a time). */
  readonly formGuard = new DirtyGuard(() => [
    this.adjustItemId, this.adjustDirection, this.adjustQuantity, this.adjustReason,
    this.transferItemId, this.transferQuantity, this.transferDestStoreId, this.transferNotes,
    this.addStoreId, this.addVariantId, this.addQuantity, this.addReason,
  ]);

  constructor(
    private inventoryApi: InventoryApi,
    private categoriesApi: CategoriesApi,
    private storesApi: StoresApi,
  ) {}

  private list$ = new Subject<number>();
  /** true reads the figures; false drops a read in flight (they follow the table, see `load`). */
  readonly overview$ = new Subject<boolean>();
  private overviewDue = false;

  ngOnInit(): void {
    this.sort.set(this.url.sort(['name', 'sku', 'store', 'onHand', 'reorderPoint', 'lastUpdated']));
    this.searchQuery = this.url.text('search');
    this.categoryFilter = this.url.text('category');
    this.statusFilter = this.url.oneOf('status', this.statusFilters, ALL_FILTER);
    this.storeFilter = this.url.text('store');

    this.list$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        this.url.write({
          search: this.searchQuery.trim(), category: this.categoryFilter, status: this.statusFilter, store: this.storeFilter, sort: this.sort(), page,
        });
        return this.inventoryApi.list({
          search: this.searchQuery.trim() || undefined,
          category: this.categoryFilter === ALL_FILTER ? undefined : this.categoryFilter,
          status: this.statusFilter === ALL_FILTER ? undefined : this.statusFilter,
          storeId: this.storeFilter || undefined,
          sort: this.sort(),
          page,
          pageSize: PAGE_SIZES.inventory,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (this.overviewDue) { this.overviewDue = false; this.overview$.next(true); }
      if (!result) { this.items.set([]); this.total.set(0); return; }
      // A page past the last one (an address saved before rows left the list): show the last.
      if (!result.items.length && result.page > 1) { this.list$.next(Math.max(1, Math.ceil(result.totalCount / PAGE_SIZES.inventory))); return; }
      this.items.set(result.items);
      this.total.set(result.totalCount);
      this.page.set(result.page);
    });

    this.overview$.pipe(
      switchMap(read => {
        this.overviewLoading.set(true);
        this.overviewError.set(null);
        if (!read) return NEVER;
        return this.inventoryApi.overview(this.storeFilter || undefined)
          .pipe(catchError(e => { this.overviewError.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.overviewLoading.set(false);
      this.overview.set(result);
    });

    this.stockable$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(() => {
        if (!this.addStoreId) return of([] as StockableVariant[]);
        this.stockableLoading.set(true);
        return this.inventoryApi.stockableVariants(this.addStoreId, this.addQuery)
          .pipe(catchError(() => of([] as StockableVariant[])));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(found => {
      this.stockableLoading.set(false);
      // Picking the first item for the user isn't a change of theirs.
      const untouched = !this.formGuard.isDirty();
      // The list shows what matches the search; the choice stays while it still matches, and
      // otherwise moves to the first match (none: nothing to add until the search finds one).
      this.stockable.set(found);
      if (!found.some(v => v.variantId === this.addVariantId)) this.addVariantId = found[0]?.variantId ?? '';
      if (untouched) this.formGuard.mark();
    });

    this.picker$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(query => {
        this.pickerLoading.set(true);
        return this.inventoryApi.list({
          search: query.trim() || undefined,
          storeId: this.storeFilter || undefined,
          page: 1,
          pageSize: PAGE_SIZES.inventoryPicker,
        }).pipe(catchError(e => { this.modalError.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.pickerLoading.set(false);
      if (!result) return;
      const selectedKey = this.pickerFor === 'adjust' ? this.adjustItemId : this.transferItemId;
      const selected = this.pickerItems().find(i => positionKey(i) === selectedKey);
      const found = result.items;
      // The chosen item stays listed (and chosen) even when the new search doesn't match it.
      this.pickerItems.set(selected && !found.some(i => positionKey(i) === selectedKey) ? [selected, ...found] : found);
      if (!selected && found.length) {
        // Picking the first item for the user isn't a change of theirs.
        const untouched = !this.formGuard.isDirty();
        if (this.pickerFor === 'adjust') this.adjustItemId = positionKey(found[0]);
        else { this.transferItemId = positionKey(found[0]); this.onTransferItemChange(); }
        if (untouched) this.formGuard.mark();
      }
    });

    this.load(this.url.page());
    // Inactive branches still hold stock rows, so they can be looked at too.
    this.storesApi.list(true).subscribe({
      next: s => {
        this.allStores.set(s);
        // A branch in the address that isn't one of the tenant's falls back to every branch.
        if (this.storeFilter && !s.some(x => x.id === this.storeFilter)) this.setStore('');
      },
      error: () => this.allStores.set([]),
    });
    this.categoriesApi.list().subscribe({
      next: cats => this.categoryNames.set(cats.map(c => c.name)),
      error: () => this.categoryNames.set([]),
    });
  }

  /**
   * Reloads the table, then the numbers (after a change to the stock, it stays on the same page). One
   * after the other: the numbers add up all the stock, seconds in a big shop, and would slow the table down.
   */
  load(page = this.page()) {
    this.overviewDue = true;
    this.overview$.next(false);
    this.list$.next(page);
  }

  /** A column header was clicked: the server sorts every row, so the list starts again from page 1. */
  setSort(sort: string): void { this.sort.set(sort); this.reloadList(); }

  /** A filter of the table changed: back to its first page. The numbers don't depend on these filters. */
  reloadList() { this.list$.next(1); }

  /** The table failed to load: ask again for the same page. */
  reloadPage() { this.list$.next(this.page()); }

  goToPage(page: number) {
    if (page >= 1 && page <= this.pageCount()) this.list$.next(page);
  }

  setStatus(status: string) {
    this.statusFilter = status;
    this.reloadList();
  }

  /** A low / out tile toggles that status filter on the table. */
  toggleStatus(status: 'low' | 'out') {
    this.setStatus(this.statusFilter === status ? ALL_FILTER : status);
  }

  setStore(storeId: string) {
    this.storeFilter = storeId;
    this.load(1);
  }

  /** Row key: one item at one store (a row not stocked yet has no id of its own). */
  readonly key = positionKey;

  get categories() { return [ALL_FILTER, ...this.categoryNames()]; }

  attributePairs(item: { attributeValues?: Record<string, string> }) {
    if (!item.attributeValues) return [];
    return Object.entries(item.attributeValues).filter(([, value]) => !!value);
  }

  /** Starts the dialog's item list: the item it was opened on, then a server search. */
  private startPicker(target: 'adjust' | 'transfer', item?: InventoryItem) {
    this.pickerFor = target;
    this.pickerQuery = '';
    this.pickerItems.set(item ? [item] : []);
    this.picker$.next('');
  }

  /** The picker's search box changed: search every item on the server. */
  searchPicker() { this.picker$.next(this.pickerQuery); }

  // ---- Adjust ----
  openAdjust(item?: InventoryItem) {
    this.startPicker('adjust', item);
    this.adjustItemId = item ? positionKey(item) : '';
    this.adjustDirection = 'add';
    this.adjustQuantity = 1;
    this.adjustReason = '';
    this.modalError.set(null);
    this.adjustOpen.set(true);
    this.formGuard.mark();
  }

  closeAdjust() { this.adjustOpen.set(false); }
  dismissAdjust() { this.formGuard.dismiss(() => this.closeAdjust()); }

  get adjustItem(): InventoryItem | undefined {
    return this.pickerItems().find(i => positionKey(i) === this.adjustItemId);
  }

  submitAdjust() {
    const item = this.adjustItem;
    if (!item) { this.modalError.set(this.transloco.translate('inventory.validation.selectItem')); return; }
    const qty = Number(this.adjustQuantity);
    if (!qty || qty <= 0) { this.modalError.set(this.transloco.translate('inventory.validation.quantityPositive')); return; }

    const change = this.adjustDirection === 'add' ? qty : -qty;
    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.adjust({ variantId: item.variantId, storeId: item.storeId, quantityChange: change, reason: this.adjustReason || undefined })
      .subscribe({
        next: () => { this.saving.set(false); this.closeAdjust(); this.load(); },
        error: e => { this.saving.set(false); this.modalError.set(this.errors.message(e)); },
      });
  }

  // ---- Transfer ----
  openTransfer(item?: InventoryItem) {
    this.startPicker('transfer', item);
    this.transferItemId = item ? positionKey(item) : '';
    this.transferQuantity = 1;
    this.transferNotes = '';
    this.transferDestStoreId = this.stores().find(s => s.id !== item?.storeId)?.id ?? '';
    this.modalError.set(null);
    this.transferOpen.set(true);
    this.formGuard.mark();
  }

  closeTransfer() { this.transferOpen.set(false); }
  dismissTransfer() { this.formGuard.dismiss(() => this.closeTransfer()); }

  get transferItem(): InventoryItem | undefined {
    return this.pickerItems().find(i => positionKey(i) === this.transferItemId);
  }

  get destStores(): Store[] {
    const src = this.transferItem;
    return this.stores().filter(s => s.id !== src?.storeId);
  }

  onTransferItemChange() {
    const src = this.transferItem;
    if (src && this.stores().find(s => s.id === this.transferDestStoreId)?.id === src.storeId) {
      this.transferDestStoreId = this.destStores[0]?.id ?? '';
    }
  }

  submitTransfer() {
    const item = this.transferItem;
    if (!item) { this.modalError.set(this.transloco.translate('inventory.validation.selectItem')); return; }
    if (!this.transferDestStoreId) { this.modalError.set(this.transloco.translate('inventory.validation.selectDestination')); return; }
    const qty = Number(this.transferQuantity);
    if (!qty || qty <= 0) { this.modalError.set(this.transloco.translate('inventory.validation.quantityPositive')); return; }
    if (qty > item.onHand) {
      // Same message the API returns for this rule, so the wording doesn't depend on which side caught it.
      this.modalError.set(this.transloco.translate('errors.INVENTORY.INSUFFICIENT_STOCK', { available: item.onHand, requested: qty }));
      return;
    }

    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.transfer({
      sourceStoreId: item.storeId,
      destinationStoreId: this.transferDestStoreId,
      notes: this.transferNotes || undefined,
      items: [{ variantId: item.variantId, quantity: qty }],
    }).subscribe({
      next: () => { this.saving.set(false); this.closeTransfer(); this.load(); },
      error: e => { this.saving.set(false); this.modalError.set(this.errors.message(e)); },
    });
  }

  // ---- Reorder point ----
  openReorder(item: InventoryItem) {
    this.reorderItemId = positionKey(item);
    this.reorderValue = item.reorderPoint;
    this.modalError.set(null);
    this.reorderOpen.set(true);
  }

  closeReorder() { this.reorderOpen.set(false); }

  get reorderItem(): InventoryItem | undefined {
    return this.items().find(i => positionKey(i) === this.reorderItemId);
  }

  submitReorder() {
    const item = this.reorderItem;
    if (!item) { this.modalError.set(this.transloco.translate('inventory.validation.selectItem')); return; }
    const value = Number(this.reorderValue);
    if (!Number.isInteger(value) || value < 0) {
      this.modalError.set(this.transloco.translate('inventory.validation.reorderWholeNumber'));
      return;
    }

    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.setReorderPoint({ variantId: item.variantId, storeId: item.storeId, reorderPoint: value })
      .subscribe({
        next: () => { this.saving.set(false); this.closeReorder(); this.load(); },
        error: e => { this.saving.set(false); this.modalError.set(this.errors.message(e)); },
      });
  }

  // ---- Transfer history ----
  openHistory() {
    this.historyStoreId = '';
    this.expandedTransferId.set(null);
    this.historyOpen.set(true);
    this.loadHistory();
  }

  closeHistory() { this.historyOpen.set(false); }

  loadHistory() {
    this.historyLoading.set(true);
    this.historyError.set(null);
    this.inventoryApi.transferHistory({ storeId: this.historyStoreId || undefined }).subscribe({
      next: result => { this.history.set(result.items); this.historyLoading.set(false); },
      error: e => {
        this.history.set([]);
        this.historyError.set(this.errors.message(e));
        this.historyLoading.set(false);
      },
    });
  }

  /** Badge colour for a transfer status code (`TransferStatus`). */
  transferBadge(status: string): string {
    switch (status) {
      case 'Completed': return 'badge-success';
      case 'Pending':
      case 'InTransit': return 'badge-info';
      case 'Cancelled': return 'badge-error';
      default: return 'badge-primary';
    }
  }

  toggleTransfer(id: string) {
    this.expandedTransferId.update(current => (current === id ? null : id));
  }

  // ---- Add item to stock ----
  openAdd() {
    this.addStoreId = this.stores()[0]?.id ?? '';
    this.addVariantId = '';
    this.addQuantity = 1;
    this.addReason = this.transloco.translate('inventory.add.defaultReason');
    this.addQuery = '';
    this.modalError.set(null);
    this.stockable.set([]);
    this.addOpen.set(true);
    this.formGuard.mark();
    if (this.addStoreId) this.loadStockable();
  }

  closeAdd() { this.addOpen.set(false); }
  dismissAdd() { this.formGuard.dismiss(() => this.closeAdd()); }

  /** The branch changed: search again there (the chosen item belongs to the old branch's list). */
  loadStockable() {
    this.addVariantId = '';
    this.stockable.set([]);
    if (!this.addStoreId) return;
    this.stockable$.next();
  }

  /** The Add item search box changed: search the items not stocked at the branch, on the server. */
  searchStockable() { this.stockable$.next(); }

  submitAdd() {
    if (!this.addStoreId) { this.modalError.set(this.transloco.translate('inventory.validation.selectStore')); return; }
    if (!this.addVariantId) { this.modalError.set(this.transloco.translate('inventory.validation.selectProduct')); return; }
    const qty = Number(this.addQuantity);
    if (!qty || qty <= 0) { this.modalError.set(this.transloco.translate('inventory.validation.quantityPositive')); return; }

    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.adjust({ variantId: this.addVariantId, storeId: this.addStoreId, quantityChange: qty, reason: this.addReason || undefined })
      .subscribe({
        next: () => { this.saving.set(false); this.closeAdd(); this.load(); },
        error: e => { this.saving.set(false); this.modalError.set(this.errors.message(e)); },
      });
  }
}
