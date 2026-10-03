import { Component, OnInit, computed, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { StaticDataService } from '../../core/services/static-data.service';
import { AuthService } from '../../core/auth/auth.service';
import { LocaleFormatService } from '../../core/i18n/locale-format.service';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { initialsOf } from '../../shared/utils/initials';

interface CartItem { id: number; name: string; price: number; category: string; qty: number; sku: string; }

@Component({
  selector: 'app-pos',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './pos.component.html',
  styleUrl: './pos.component.scss'
})
export class PosComponent implements OnInit {
  private auth = inject(AuthService);
  private format = inject(LocaleFormatService);

  /** Signed-in cashier's initials. */
  readonly initials = computed(() => initialsOf(this.auth.user()?.username ?? ''));

  get currencySymbol(): string { return this.format.currencySymbol; }

  categories: string[] = [];
  activeCategory = 'All';
  products: any[] = [];
  filteredProducts: any[] = [];
  cart: CartItem[] = [];
  discountPct = 0;
  barcodeQuery = '';
  showPaymentModal = false;
  showSuccess = false;
  selectedPayment = 'cash';
  cashInput = 0;
  orderCounter = 1;
  lastOrderId = '';
  TAX_RATE = 0.08;

  hueMap: Record<string, number> = { Tops:210,Bottoms:240,Shoes:30,Accessories:160,Dresses:330,Outerwear:200,Activewear:170 };

  constructor(private data: StaticDataService) {}

  ngOnInit() {
    this.categories = this.data.posCategories;
    this.products = this.data.posProducts;
    this.filterProducts();
  }

  filterProducts() {
    this.filteredProducts = this.activeCategory === 'All'
      ? this.products
      : this.products.filter(p => p.category === this.activeCategory);
  }

  setCategory(cat: string) { this.activeCategory = cat; this.filterProducts(); }

  tileGradient(cat: string) {
    const h = this.hueMap[cat] || 260;
    return `linear-gradient(135deg, hsla(${h},40%,20%,0.5), hsla(${h},30%,10%,0.3))`;
  }

  addToCart(product: any) {
    if (product.stock === 'out') return;
    const existing = this.cart.find(i => i.id === product.id);
    if (existing) { existing.qty++; }
    else { this.cart.push({ id: product.id, name: product.name, price: product.price, category: product.category, qty: 1, sku: `SKU-${String(product.id).padStart(4,'0')}` }); }
  }

  changeQty(id: number, delta: number) {
    const item = this.cart.find(i => i.id === id);
    if (!item) return;
    item.qty += delta;
    if (item.qty <= 0) this.cart = this.cart.filter(i => i.id !== id);
  }

  removeFromCart(id: number) { this.cart = this.cart.filter(i => i.id !== id); }

  get cartCount() { return this.cart.reduce((s, i) => s + i.qty, 0); }
  get subtotal()  { return this.cart.reduce((s, i) => s + i.price * i.qty, 0); }
  get discount()  { return this.subtotal * (this.discountPct / 100); }
  get tax()       { return (this.subtotal - this.discount) * this.TAX_RATE; }
  get total()     { return this.subtotal - this.discount + this.tax; }
  get change()    { return Math.max(0, this.cashInput - this.total); }

  setDiscount(pct: number) { this.discountPct = pct; }

  openPayment() { if (this.cart.length === 0) return; this.showPaymentModal = true; this.showSuccess = false; this.cashInput = 0; }
  closePayment() { this.showPaymentModal = false; }

  completePayment() {
    this.lastOrderId = `PMS-${String(this.orderCounter++).padStart(5,'0')}`;
    this.showSuccess = true;
  }

  newTransaction() {
    this.cart = []; this.discountPct = 0;
    this.showPaymentModal = false; this.showSuccess = false;
  }

  voidCart() { this.cart = []; this.discountPct = 0; }

  handleBarcode(event: KeyboardEvent) {
    if (event.key !== 'Enter' || !this.barcodeQuery.trim()) return;
    const q = this.barcodeQuery.toLowerCase();
    const match = this.products.find(p => p.name.toLowerCase().includes(q));
    if (match) { this.addToCart(match); this.barcodeQuery = ''; }
  }

  quickAmounts(): number[] {
    const t = this.total;
    return [...new Set([Math.ceil(t/10)*10, Math.ceil(t/20)*20, Math.ceil(t/50)*50])].slice(0,3);
  }
}
