import { Component } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({ selector:'app-pricing', standalone:true, imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES], templateUrl:'./pricing.component.html', styleUrl:'./pricing.component.scss' })
export class PricingComponent {
  statusFilter = 'All';
  showModal = false;
  /** Type codes → `pricing.type.*`. */
  readonly promotionTypes = ['percentage', 'fixed', 'buyXGetY', 'bundle'] as const;

  /** Status codes → `pricing.status.*`; counts come from the data. */
  get summary() {
    const colors = { Active: 'var(--color-success)', Scheduled: 'var(--color-info)', Expired: 'var(--text-muted)' };
    return (['Active', 'Scheduled', 'Expired'] as const).map(status => ({
      status, color: colors[status], count: this.data.promotions.filter(p => p.status === status).length,
    }));
  }
  constructor(public data: StaticDataService) {}
  get filtered() {
    return this.data.promotions.filter(p => this.statusFilter === 'All' || p.status === this.statusFilter);
  }
  statusClass(s: string) { return { Active:'badge-success', Scheduled:'badge-info', Expired:'badge-error' }[s] ?? ''; }
}
