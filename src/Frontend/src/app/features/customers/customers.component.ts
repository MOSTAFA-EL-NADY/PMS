import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({
  selector: 'app-customers',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './customers.component.html',
  styleUrl: './customers.component.scss'
})
export class CustomersComponent {
  searchQuery = '';
  tierFilter  = 'All';
  tiers = ['All','Bronze','Silver','Gold','Platinum'];

  constructor(public data: StaticDataService) {}

  get filtered() {
    return this.data.customers.filter(c => {
      const matchSearch = !this.searchQuery || c.name.toLowerCase().includes(this.searchQuery.toLowerCase()) || c.email.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchTier   = this.tierFilter === 'All' || c.tier === this.tierFilter;
      return matchSearch && matchTier;
    });
  }

  tierBadgeClass(tier: string) {
    return { Bronze:'badge-primary', Silver:'badge-info', Gold:'badge-warning', Platinum:'badge-success' }[tier] ?? 'badge-primary';
  }

  get totalCustomers()  { return this.data.customers.length; }
  get platinumCount()   { return this.data.customers.filter(c => c.tier === 'Platinum').length; }
  get avgSpend()        { return (this.data.customers.reduce((s,c)=>s+c.totalSpent,0)/this.data.customers.length).toFixed(0); }
  get totalPoints()     { return this.data.customers.reduce((s,c)=>s+c.loyaltyPoints,0).toLocaleString(); }

  getInitials(name: string): string {
    return name.split(' ').map(n => n[0]).join('');
  }
}
