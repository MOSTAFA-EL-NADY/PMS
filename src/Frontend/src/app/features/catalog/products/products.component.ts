import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TitleCasePipe } from '@angular/common';
import { StaticDataService, Product } from '../../../core/services/static-data.service';

@Component({
  selector: 'app-products',
  standalone: true,
  imports: [FormsModule, TitleCasePipe],
  templateUrl: './products.component.html',
  styleUrl: './products.component.scss'
})
export class ProductsComponent {
  searchQuery = '';
  categoryFilter = 'All';
  statusFilter = 'All';
  showModal = false;
  editingProduct: Partial<Product> | null = null;

  categories = ['All','Tops','Bottoms','Shoes','Accessories','Dresses','Outerwear','Activewear'];

  constructor(public data: StaticDataService) {}

  get filtered() {
    return this.data.products.filter(p => {
      const matchSearch = !this.searchQuery || p.name.toLowerCase().includes(this.searchQuery.toLowerCase()) || p.sku.toLowerCase().includes(this.searchQuery.toLowerCase());
      const matchCat    = this.categoryFilter === 'All' || p.category === this.categoryFilter;
      const matchStatus = this.statusFilter   === 'All' || p.status   === this.statusFilter.toLowerCase();
      return matchSearch && matchCat && matchStatus;
    });
  }

  stockStatus(p: Product) {
    if (p.stock === 0) return 'out';
    if (p.stock < 10) return 'low';
    return 'in-stock';
  }

  openAdd()  { this.editingProduct = { status: 'active' }; this.showModal = true; }
  openEdit(p: Product) { this.editingProduct = { ...p }; this.showModal = true; }
  closeModal() { this.showModal = false; this.editingProduct = null; }
  save() { this.closeModal(); }
}
