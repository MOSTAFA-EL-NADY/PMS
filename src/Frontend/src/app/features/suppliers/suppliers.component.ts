import { Component } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({ selector:'app-suppliers', standalone:true, imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES], templateUrl:'./suppliers.component.html', styleUrl:'./suppliers.component.scss' })
export class SuppliersComponent {
  searchQuery = '';
  statusFilter = 'All';
  constructor(public data: StaticDataService) {}
  get filtered() {
    return this.data.suppliers.filter(s => {
      const matchSearch = !this.searchQuery || s.name.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchStatus = this.statusFilter === 'All' || s.status === this.statusFilter;
      return matchSearch && matchStatus;
    });
  }
  stars(rating: number) { return Array.from({length:5},(_, i)=>i<Math.round(rating)); }
}
