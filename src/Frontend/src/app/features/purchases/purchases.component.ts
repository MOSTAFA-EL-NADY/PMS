import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({ selector:'app-purchases', standalone:true, imports:[FormsModule], templateUrl:'./purchases.component.html', styleUrl:'./purchases.component.scss' })
export class PurchasesComponent {
  searchQuery = '';
  statusFilter = 'All';
  statuses = ['All','Pending','Ordered','Received','Partial'];
  constructor(public data: StaticDataService) {}
  get filtered() {
    return this.data.purchaseOrders.filter(p => {
      const matchSearch = !this.searchQuery || p.id.toLowerCase().includes(this.searchQuery.toLowerCase()) || p.supplier.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchStatus = this.statusFilter === 'All' || p.status === this.statusFilter;
      return matchSearch && matchStatus;
    });
  }
  statusClass(s: string) { return { Pending:'badge-warning', Ordered:'badge-info', Received:'badge-success', Partial:'badge-primary' }[s] ?? ''; }
}
