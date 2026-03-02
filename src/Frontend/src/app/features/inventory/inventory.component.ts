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

  constructor(public data: StaticDataService) {}

  get filtered() {
    return this.data.inventoryItems.filter(i => {
      const matchSearch = !this.searchQuery || i.productName.toLowerCase().includes(this.searchQuery.toLowerCase()) || i.sku.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchStatus = this.statusFilter === 'All' || i.status === this.statusFilter;
      return matchSearch && matchStatus;
    });
  }

  get lowStockCount() { return this.data.inventoryItems.filter(i => i.status === 'low').length; }
  get outOfStockCount(){ return this.data.inventoryItems.filter(i => i.status === 'out').length; }
  get inStockCount()  { return this.data.inventoryItems.filter(i => i.status === 'in-stock').length; }
}
