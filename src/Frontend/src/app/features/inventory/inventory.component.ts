import { Component, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { InventoryApi } from '../../core/api/inventory.api';
import { CategoriesApi } from '../../core/api/catalog.api';
import { InventoryItem } from '../../core/models/inventory.models';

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
  categoryNames = signal<string[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);

  constructor(private inventoryApi: InventoryApi, private categoriesApi: CategoriesApi) {}

  ngOnInit(): void {
    this.load();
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

  get categories() {
    return ['All', ...this.categoryNames()];
  }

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
}
