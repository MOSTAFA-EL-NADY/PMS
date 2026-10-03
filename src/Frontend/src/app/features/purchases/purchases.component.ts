import { Component } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({ selector:'app-purchases', standalone:true, imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES], templateUrl:'./purchases.component.html', styleUrl:'./purchases.component.scss' })
export class PurchasesComponent {
  searchQuery = '';
  statusFilter = 'All';
  statuses = ['All','Pending','Ordered','Received','Partial'];
  /** Status codes → `purchases.status.*`; counts come from the data rather than being hard-coded. */
  get summary() {
    return (['Pending','Ordered','Partial','Received'] as const).map(status => ({
      status, count: this.data.purchaseOrders.filter(p => p.status === status).length,
    }));
  }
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
