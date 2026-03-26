import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './inventory.component.html',
  styleUrl: './inventory.component.scss'
})
export class InventoryComponent {
  searchQuery = '';
  statusFilter = 'All';
  categoryFilter = 'All';

  constructor(public data: StaticDataService) {}

  get categories() {
    return ['All', ...this.data.productCategories.map((category) => category.name)];
  }

  get filtered() {
    return this.data.inventoryItems.filter(i => {
      const matchSearch = !this.searchQuery || i.productName.toLowerCase().includes(this.searchQuery.toLowerCase()) || i.sku.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchStatus = this.statusFilter === 'All' || i.status === this.statusFilter;
      const matchCategory = this.categoryFilter === 'All' || i.category === this.categoryFilter;
      return matchSearch && matchStatus && matchCategory;
    });
  }

  attributePairs(item: { attributeValues?: Record<string, string> }) {
    if (!item.attributeValues) return [];
    return Object.entries(item.attributeValues).filter(([, value]) => !!value);
  }

  get lowStockCount() { return this.data.inventoryItems.filter(i => i.status === 'low').length; }
  get outOfStockCount(){ return this.data.inventoryItems.filter(i => i.status === 'out').length; }
  get inStockCount()  { return this.data.inventoryItems.filter(i => i.status === 'in-stock').length; }
}
