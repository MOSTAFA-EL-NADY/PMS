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

  constructor(public data: StaticDataService) {}

  get categories() {
    return ['All', ...this.data.productCategories.map((category) => category.name)];
  }

  get selectableCategories() {
    return this.data.productCategories.map((category) => category.name);
  }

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

  getCategoryAttributes(categoryName?: string) {
    if (!categoryName) return [];
    return this.data.productCategories.find((category) => category.name === categoryName)?.attributes ?? [];
  }

  attributePairs(product: { attributeValues?: Record<string, string> }) {
    if (!product.attributeValues) return [];
    return Object.entries(product.attributeValues).filter(([, value]) => !!value);
  }

  ensureAttributeValues(): Record<string, string> {
    if (!this.editingProduct) return {};
    if (!this.editingProduct.attributeValues) {
      this.editingProduct.attributeValues = {};
    }
    return this.editingProduct.attributeValues;
  }

  onCategoryChange(categoryName: string) {
    if (!this.editingProduct) return;
    const nextValues: Record<string, string> = {};
    for (const attribute of this.getCategoryAttributes(categoryName)) {
      nextValues[attribute.key] = this.editingProduct.attributeValues?.[attribute.key] ?? '';
    }
    this.editingProduct.attributeValues = nextValues;
  }

  openAdd() {
    const defaultCategory = this.selectableCategories[0] ?? '';
    this.editingProduct = { status: 'active', category: defaultCategory, attributeValues: {} };
    this.onCategoryChange(defaultCategory);
    this.showModal = true;
  }

  openEdit(p: Product) {
    this.editingProduct = {
      ...p,
      attributeValues: { ...(p.attributeValues ?? {}) }
    };
    this.onCategoryChange(p.category);
    this.showModal = true;
  }
  closeModal() { this.showModal = false; this.editingProduct = null; }
  save() { this.closeModal(); }
}
