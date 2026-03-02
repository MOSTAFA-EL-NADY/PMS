import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({ selector:'app-pricing', standalone:true, imports:[FormsModule], templateUrl:'./pricing.component.html', styleUrl:'./pricing.component.scss' })
export class PricingComponent {
  statusFilter = 'All';
  showModal = false;
  constructor(public data: StaticDataService) {}
  get filtered() {
    return this.data.promotions.filter(p => this.statusFilter === 'All' || p.status === this.statusFilter);
  }
  statusClass(s: string) { return { Active:'badge-success', Scheduled:'badge-info', Expired:'badge-error' }[s] ?? ''; }
}
