import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TitleCasePipe } from '@angular/common';
import { ProductsApi, CategoriesApi } from '../../../core/api/catalog.api';
import { CategoryDto, ProductListItem, SaveProductRequest } from '../../../core/models/catalog.models';

interface ProductForm {
  id?: string;
  name: string;
  sku: string;
  barcode?: string;
  category: string;
  price: number;
  cost: number;
  status: 'active' | 'draft';
  attributeValues: Record<string, string>;
}

@Component({
  selector: 'app-products',
  standalone: true,
  imports: [FormsModule, TitleCasePipe],
  templateUrl: './products.component.html',
  styleUrl: './products.component.scss'
})
export class ProductsComponent implements OnInit {
  searchQuery = '';
  categoryFilter = 'All';
  statusFilter = 'All';
  showModal = false;
  editingProduct: ProductForm | null = null;

  products = signal<ProductListItem[]>([]);
  productCategories = signal<CategoryDto[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);
  saving = signal(false);

  constructor(private productsApi: ProductsApi, private categoriesApi: CategoriesApi) {}

  ngOnInit(): void {
    this.loadCategories();
    this.loadProducts();
  }

  loadProducts() {
    this.loading.set(true);
    this.error.set(null);
    this.productsApi.list({ pageSize: 200 }).subscribe({
      next: result => { this.products.set(result.items); this.loading.set(false); },
      error: err => { this.error.set(err?.message ?? 'Failed to load products.'); this.loading.set(false); },
    });
  }

  loadCategories() {
    this.categoriesApi.list().subscribe({
      next: cats => this.productCategories.set(cats),
      error: () => this.productCategories.set([]),
    });
  }

  get categories() {
    return ['All', ...this.productCategories().map(c => c.name)];
  }

  get selectableCategories() {
    return this.productCategories().map(c => c.name);
  }

  get filtered(): ProductListItem[] {
    const term = this.searchQuery.toLowerCase();
    return this.products().filter(p => {
      const matchSearch = !term || p.name.toLowerCase().includes(term) || p.sku.toLowerCase().includes(term);
      const matchCat = this.categoryFilter === 'All' || p.category === this.categoryFilter;
      const matchStatus = this.statusFilter === 'All' || p.status === this.statusFilter.toLowerCase();
      return matchSearch && matchCat && matchStatus;
    });
  }

  stockStatus(p: ProductListItem) {
    if (p.stock === null || p.stock === undefined) return 'unknown';
    if (p.stock === 0) return 'out';
    if (p.stock < 10) return 'low';
    return 'in-stock';
  }

  getCategoryAttributes(categoryName?: string) {
    if (!categoryName) return [];
    return this.productCategories().find(c => c.name === categoryName)?.attributes ?? [];
  }

  attributePairs(product: { attributeValues?: Record<string, string> }) {
    if (!product.attributeValues) return [];
    return Object.entries(product.attributeValues).filter(([, value]) => !!value);
  }

  ensureAttributeValues(): Record<string, string> {
    if (!this.editingProduct) return {};
    this.editingProduct.attributeValues ??= {};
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
    this.editingProduct = { name: '', sku: '', price: 0, cost: 0, status: 'active', category: defaultCategory, attributeValues: {} };
    this.onCategoryChange(defaultCategory);
    this.error.set(null);
    this.showModal = true;
  }

  openEdit(p: ProductListItem) {
    this.editingProduct = {
      id: p.id,
      name: p.name,
      sku: p.sku,
      barcode: p.barcode,
      category: p.category,
      price: p.price,
      cost: p.cost,
      status: p.status,
      attributeValues: { ...(p.attributeValues ?? {}) },
    };
    this.onCategoryChange(p.category);
    this.error.set(null);
    this.showModal = true;
  }

  closeModal() { this.showModal = false; this.editingProduct = null; }

  save() {
    if (!this.editingProduct) return;
    const form = this.editingProduct;
    const request: SaveProductRequest = {
      name: form.name,
      category: form.category,
      sku: form.sku,
      barcode: form.barcode,
      price: Number(form.price) || 0,
      cost: Number(form.cost) || 0,
      status: form.status,
      attributeValues: form.attributeValues ?? {},
    };

    this.saving.set(true);
    this.error.set(null);
    const done = () => { this.saving.set(false); this.closeModal(); this.loadProducts(); };
    const fail = (err: any) => { this.saving.set(false); this.error.set(err?.message ?? 'Failed to save product.'); };

    if (form.id) {
      this.productsApi.update(form.id, request).subscribe({ next: done, error: fail });
    } else {
      this.productsApi.create(request).subscribe({ next: done, error: fail });
    }
  }
}
