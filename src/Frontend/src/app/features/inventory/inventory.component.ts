import { Component, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { InventoryApi } from '../../core/api/inventory.api';
import { CategoriesApi } from '../../core/api/catalog.api';
import { StoresApi } from '../../core/api/organization.api';
import { InventoryItem, StockableVariant, StockTransfer, Store } from '../../core/models/inventory.models';

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [FormsModule, DatePipe],
  templateUrl: './inventory.component.html',
  styleUrl: './inventory.component.scss'
})
export class InventoryComponent implements OnInit {
  searchQuery = '';
  statusFilter = 'All';
  categoryFilter = 'All';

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
  addReason = 'Initial stock';
  stockable = signal<StockableVariant[]>([]);

  saving = signal(false);
  modalError = signal<string | null>(null);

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
    this.inventoryApi.list({ pageSize: 200 }).subscribe({
      next: result => { this.items.set(result.items); this.loading.set(false); },
      error: err => { this.error.set(err?.error?.error ?? err?.message ?? 'Failed to load inventory.'); this.loading.set(false); },
    });
  }

  get categories() { return ['All', ...this.categoryNames()]; }

  get filtered(): InventoryItem[] {
    const term = this.searchQuery.toLowerCase();
    return this.items().filter(i => {
      const matchSearch = !term || i.productName.toLowerCase().includes(term) || i.sku.toLowerCase().includes(term);
      const matchStatus = this.statusFilter === 'All' || i.status === this.statusFilter;
      const matchCategory = this.categoryFilter === 'All' || i.category === this.categoryFilter;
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
  }

  closeAdjust() { this.adjustOpen.set(false); }

  get adjustItem(): InventoryItem | undefined {
    return this.items().find(i => i.id === this.adjustItemId);
  }

  submitAdjust() {
    const item = this.adjustItem;
    if (!item) { this.modalError.set('Select an item.'); return; }
    const qty = Number(this.adjustQuantity);
    if (!qty || qty <= 0) { this.modalError.set('Quantity must be greater than zero.'); return; }

    const change = this.adjustDirection === 'add' ? qty : -qty;
    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.adjust({ variantId: item.variantId, storeId: item.storeId, quantityChange: change, reason: this.adjustReason || undefined })
      .subscribe({
        next: () => { this.saving.set(false); this.closeAdjust(); this.load(); },
        error: e => { this.saving.set(false); this.modalError.set(e?.error?.error ?? e?.message ?? 'Adjustment failed.'); },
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
  }

  closeTransfer() { this.transferOpen.set(false); }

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
    if (!item) { this.modalError.set('Select an item.'); return; }
    if (!this.transferDestStoreId) { this.modalError.set('Select a destination store.'); return; }
    const qty = Number(this.transferQuantity);
    if (!qty || qty <= 0) { this.modalError.set('Quantity must be greater than zero.'); return; }
    if (qty > item.onHand) { this.modalError.set(`Only ${item.onHand} on hand at source.`); return; }

    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.transfer({
      sourceStoreId: item.storeId,
      destinationStoreId: this.transferDestStoreId,
      notes: this.transferNotes || undefined,
      items: [{ variantId: item.variantId, quantity: qty }],
    }).subscribe({
      next: () => { this.saving.set(false); this.closeTransfer(); this.load(); },
      error: e => { this.saving.set(false); this.modalError.set(e?.error?.error ?? e?.message ?? 'Transfer failed.'); },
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
    if (!item) { this.modalError.set('Select an item.'); return; }
    const value = Number(this.reorderValue);
    if (!Number.isInteger(value) || value < 0) {
      this.modalError.set('Reorder point must be zero or a positive whole number.');
      return;
    }

    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.setReorderPoint({ variantId: item.variantId, storeId: item.storeId, reorderPoint: value })
      .subscribe({
        next: () => { this.saving.set(false); this.closeReorder(); this.load(); },
        error: e => { this.saving.set(false); this.modalError.set(e?.error?.error ?? e?.message ?? 'Failed to update reorder point.'); },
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
    this.inventoryApi.transferHistory({ storeId: this.historyStoreId || undefined, pageSize: 100 }).subscribe({
      next: result => { this.history.set(result.items); this.historyLoading.set(false); },
      error: e => {
        this.history.set([]);
        this.historyError.set(e?.error?.error ?? e?.message ?? 'Failed to load transfer history.');
        this.historyLoading.set(false);
      },
    });
  }

  toggleTransfer(id: string) {
    this.expandedTransferId.update(current => (current === id ? null : id));
  }

  // ---- Add item to stock ----
  openAdd() {
    this.addStoreId = this.stores()[0]?.id ?? '';
    this.addVariantId = '';
    this.addQuantity = 1;
    this.addReason = 'Initial stock';
    this.modalError.set(null);
    this.stockable.set([]);
    this.addOpen.set(true);
    if (this.addStoreId) this.loadStockable();
  }

  closeAdd() { this.addOpen.set(false); }

  loadStockable() {
    if (!this.addStoreId) { this.stockable.set([]); return; }
    this.inventoryApi.stockableVariants(this.addStoreId).subscribe({
      next: list => {
        this.stockable.set(list);
        if (!list.some(v => v.variantId === this.addVariantId)) this.addVariantId = list[0]?.variantId ?? '';
      },
      error: () => this.stockable.set([]),
    });
  }

  submitAdd() {
    if (!this.addStoreId) { this.modalError.set('Select a store.'); return; }
    if (!this.addVariantId) { this.modalError.set('Select a product.'); return; }
    const qty = Number(this.addQuantity);
    if (!qty || qty <= 0) { this.modalError.set('Quantity must be greater than zero.'); return; }

    this.saving.set(true);
    this.modalError.set(null);
    this.inventoryApi.adjust({ variantId: this.addVariantId, storeId: this.addStoreId, quantityChange: qty, reason: this.addReason || undefined })
      .subscribe({
        next: () => { this.saving.set(false); this.closeAdd(); this.load(); },
        error: e => { this.saving.set(false); this.modalError.set(e?.error?.error ?? e?.message ?? 'Failed to add stock.'); },
      });
  }
}
