import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../../core/services/static-data.service';

@Component({ selector:'app-users', standalone:true, imports:[FormsModule], templateUrl:'./users.component.html', styleUrl:'./users.component.scss' })
export class UsersComponent {
  searchQuery = '';
  roleFilter  = 'All';
  showModal   = false;
  roles = ['All','Admin','Manager','Cashier'];
  newUser = { name:'', email:'', role:'Cashier', store:'Downtown Store', status:'Active' };
  constructor(public data: StaticDataService) {}
  get filtered() {
    return this.data.users.filter(u => {
      const matchSearch = !this.searchQuery || u.name.toLowerCase().includes(this.searchQuery.toLowerCase()) || u.email.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchRole   = this.roleFilter === 'All' || u.role === this.roleFilter;
      return matchSearch && matchRole;
    });
  }
  roleBadgeClass(r: string) { return { Admin:'badge-primary', Manager:'badge-info', Cashier:'badge-success' }[r] ?? ''; }
  save() { this.showModal = false; this.newUser = { name:'', email:'', role:'Cashier', store:'Downtown Store', status:'Active' }; }
}
