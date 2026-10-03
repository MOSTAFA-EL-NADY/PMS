import { Component } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({ selector:'app-returns', standalone:true, imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES], templateUrl:'./returns.component.html', styleUrl:'./returns.component.scss' })
export class ReturnsComponent {
  searchQuery = '';
  statusFilter = 'All';
  statuses = ['All','Pending','Approved','Rejected','Completed'];
  constructor(public data: StaticDataService) {}
  get filtered() {
    return this.data.returns.filter(r => {
      const matchSearch = !this.searchQuery || r.id.includes(this.searchQuery) || r.orderId.includes(this.searchQuery) || (r.customer ?? '').toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchStatus = this.statusFilter === 'All' || r.status === this.statusFilter;
      return matchSearch && matchStatus;
    });
  }
  statusClass(s: string) { return { Pending:'badge-warning', Approved:'badge-info', Rejected:'badge-error', Completed:'badge-success' }[s] ?? ''; }
  get totalRefunds() { return this.data.returns.reduce((s,r)=>s+r.refundAmount,0); }
  get pendingCount()   { return this.data.returns.filter(r => r.status === 'Pending').length; }
  get completedCount() { return this.data.returns.filter(r => r.status === 'Completed').length; }
}
