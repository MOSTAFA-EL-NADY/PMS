import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { switchMap, of, map } from 'rxjs';
import { CategoriesApi, ProductsApi } from '../../../core/api/catalog.api';
import { PurchaseOrdersApi } from '../../../core/api/purchasing.api';
import { FIELD_LENGTHS, PRICE_SCALE } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { CategoryDto } from '../../../core/models/catalog.models';
import { PurchasableVariant } from '../../../core/models/purchasing.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';

/** What the dialog hands back: the new item, with the cost the user typed for this purchase. */
export type QuickCreatedItem = PurchasableVariant;

/**
 * "No item has this code — add it now": the few fields an item needs to be bought and sold (name,
 * category, selling price, this purchase's cost), with the scanned code as its barcode and SKU.
 * A category can be added on the spot. On save the item is created and handed back, ready to go
 * onto the purchase as a line.
 */
@Component({
  selector: 'app-quick-product-dialog',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, DialogDirective],
  templateUrl: './quick-product-dialog.component.html',
  styleUrl: './quick-product-dialog.component.scss',
})
export class QuickProductDialogComponent implements OnInit {
  private productsApi = inject(ProductsApi);
  private categoriesApi = inject(CategoriesApi);
  private ordersApi = inject(PurchaseOrdersApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  /** The scanned or typed code no item has. */
  readonly code = input('');
  readonly created = output<QuickCreatedItem>();
  readonly closed = output<void>();

  readonly lengths = FIELD_LENGTHS;
  readonly priceStep = 1 / 10 ** PRICE_SCALE;

  categories = signal<CategoryDto[]>([]);
  /** Typing a new category's name instead of choosing one. */
  addingCategory = signal(false);

  name = '';
  category = '';
  newCategory = '';
  price: number | null = null;
  cost: number | null = null;
  barcode = '';
  sku = '';

  saving = signal(false);
  /** Asking the server for a new internal barcode. */
  generating = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void {
    this.barcode = this.code().trim();
    this.sku = this.code().trim();
    this.categoriesApi.list().subscribe({
      next: list => {
        this.categories.set(list);
        if (list.length === 1) this.category = list[0].name;
        if (!list.length) this.addingCategory.set(true);
      },
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  /**
   * Puts a new internal EAN-13 (200…) in the barcode box, for an item that came without one. The
   * box stays editable: typing or scanning a code is still the usual way.
   */
  generateBarcode(): void {
    this.generating.set(true);
    this.productsApi.generateInternalBarcode().subscribe({
      next: code => { this.generating.set(false); this.barcode = code; this.error.set(null); },
      error: e => { this.generating.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  toggleNewCategory(): void {
    this.addingCategory.update(v => !v);
    this.newCategory = '';
  }

  save(): void {
    const problem = this.validate();
    if (problem) { this.error.set(this.transloco.translate(problem)); return; }
    this.error.set(null);
    this.saving.set(true);

    const newCategory = this.addingCategory() ? this.newCategory.trim() : '';
    const category = newCategory || this.category;
    const sku = this.sku.trim();
    const cost = this.cost ?? 0;
    const category$ = newCategory ? this.categoriesApi.create(newCategory).pipe(map(() => newCategory)) : of(category);

    category$.pipe(
      // Once a new category exists, a retry must not try to create it again.
      switchMap(name => {
        if (newCategory) {
          this.categories.update(list => [...list, { id: '', name, attributes: [] }]);
          this.category = name;
          this.addingCategory.set(false);
        }
        return this.productsApi.create({
          name: this.name.trim(), category: name, price: this.price ?? 0, cost, status: 'active',
          variants: [{ sku, barcode: this.barcode.trim() || undefined, sellingPrice: this.price ?? 0, costPrice: cost, isPrimary: true, isActive: true, attributeValues: {} }],
        });
      }),
      switchMap(() => this.ordersApi.lookup(sku)),
    ).subscribe({
      next: item => { this.saving.set(false); this.created.emit({ ...item, costPrice: cost }); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** The translation key of the first missing or invalid field, if any. */
  private validate(): string | null {
    if (!this.name.trim()) return 'purchases.quickCreate.errors.name';
    if (this.addingCategory() ? !this.newCategory.trim() : !this.category) return 'purchases.quickCreate.errors.category';
    if (this.price === null || Number.isNaN(this.price) || this.price < 0) return 'purchases.quickCreate.errors.price';
    if (this.cost !== null && (Number.isNaN(this.cost) || this.cost < 0)) return 'purchases.quickCreate.errors.cost';
    if (!this.sku.trim()) return 'purchases.quickCreate.errors.sku';
    return null;
  }
}
