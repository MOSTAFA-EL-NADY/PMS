import { Component, OnInit, computed, signal, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../shared/utils/dirty-guard';
import { ALL_FILTER, FIELD_LENGTHS } from '../../core/config/app-constants';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { InventoryApi } from '../../core/api/inventory.api';
import { CategoriesApi } from '../../core/api/catalog.api';
import { StoresApi } from '../../core/api/organization.api';
import { InventoryItem, StockableVariant, StockTransfer, Store } from '../../core/models/inventory.models';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { NumberStepperComponent } from '../../shared/components/number-stepper/number-stepper.component';

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [NumberStepperComponent, FormsModule, ...LOCALE_PIPES, TranslocoDirective, DialogDirective, UnsavedHintComponent],
  templateUrl: './inventory.component.html',
  styleUrl: './inventory.component.scss'
})
export class InventoryComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly allFilter = ALL_FILTER;
  readonly lengths = FIELD_LENGTHS;
  /** Status tabs: everything, then each `inventory.status.*` code. */
  readonly statusFilters = [ALL_FILTER, 'in-stock', 'low', 'out'] as const;

  searchQuery = '';
  statusFilter: string = ALL_FILTER;
  categoryFilter: string = ALL_FILTER;

  items = signal<InventoryItem[]>([]);
  stores = signal<Store[]>([]);
  categoryNames = signal<string[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);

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
  stockable = signal<StockableVariant[]>([]);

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

  ngOnInit(): void {
    this.load();
    this.storesApi.list().subscribe({ next: s => this.stores.set(s), error: () => this.stores.set([]) });
    this.categoriesApi.list().subscribe({
      next: cats => this.categoryNames.set(cats.map(c => c.name)),
      error: () => this.categoryNames.set([]),
    });
  }

  load() {
    this.loading.set(true);
    this.error.set(null);
    this.inventoryApi.list().subscribe({
      next: result => { this.items.set(result.items); this.loading.set(false); },
      error: err => { this.error.set(this.errors.message(err)); this.loading.set(false); },
    });
  }

  get categories() { return [ALL_FILTER, ...this.categoryNames()]; }

  get filtered(): InventoryItem[] {
    const term = this.searchQuery.toLowerCase();
    return this.items().filter(i => {
      const matchSearch = !term || i.productName.toLowerCase().includes(term) || i.sku.toLowerCase().includes(term);
      const matchStatus = this.statusFilter === ALL_FILTER || i.status === this.statusFilter;
      const matchCategory = this.categoryFilter === ALL_FILTER || i.category === this.categoryFilter;
      return matchSearch && matchStatus && matchCategory;
    });
  }

  attributePairs(item: { attributeValues?: Record<string, string> }) {
    if (!item.attributeValues) return [];
    return Object.entries(item.attributeValues).filter(([, value]) => !!value);
  }

  readonly totalCount = computed(() => this.items().length);
  readonly lowStockCount = computed(() => this.items().filter(i => i.status === 'low').length);
  readonly outOfStockCount = computed(() => this.items().filter(i => i.status === 'out').length);
  readonly inStockCount = computed(() => this.items().filter(i => i.status === 'in-stock').length);

  // ---- Adjust ----
  openAdjust(item?: InventoryItem) {
    this.adjustItemId = item?.id ?? this.filtered[0]?.id ?? '';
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
    return this.items().find(i => i.id === this.adjustItemId);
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
    this.transferItemId = item?.id ?? this.filtered[0]?.id ?? '';
    this.transferQuantity = 1;
    this.transferNotes = '';
    const src = this.items().find(i => i.id === this.transferItemId);
    this.transferDestStoreId = this.stores().find(s => s.id !== src?.storeId)?.id ?? '';
    this.modalError.set(null);
    this.transferOpen.set(true);
    this.formGuard.mark();
  }

  closeTransfer() { this.transferOpen.set(false); }
  dismissTransfer() { this.formGuard.dismiss(() => this.closeTransfer()); }

  get transferItem(): InventoryItem | undefined {
    return this.items().find(i => i.id === this.transferItemId);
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
    this.reorderItemId = item.id;
    this.reorderValue = item.reorderPoint;
    this.modalError.set(null);
    this.reorderOpen.set(true);
  }

  closeReorder() { this.reorderOpen.set(false); }

  get reorderItem(): InventoryItem | undefined {
    return this.items().find(i => i.id === this.reorderItemId);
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
    this.modalError.set(null);
    this.stockable.set([]);
    this.addOpen.set(true);
    this.formGuard.mark();
    if (this.addStoreId) this.loadStockable();
  }

  closeAdd() { this.addOpen.set(false); }
  dismissAdd() { this.formGuard.dismiss(() => this.closeAdd()); }

  loadStockable() {
    if (!this.addStoreId) { this.stockable.set([]); return; }
    this.inventoryApi.stockableVariants(this.addStoreId).subscribe({
      next: list => {
        // Picking the first item for the user isn't a change of theirs.
        const untouched = !this.formGuard.isDirty();
        this.stockable.set(list);
        if (!list.some(v => v.variantId === this.addVariantId)) this.addVariantId = list[0]?.variantId ?? '';
        if (untouched) this.formGuard.mark();
      },
      error: () => this.stockable.set([]),
    });
  }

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
