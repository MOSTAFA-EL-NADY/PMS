import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { switchMap, of, map } from 'rxjs';
import { CategoriesApi, ProductsApi } from '../../../core/api/catalog.api';
import { PurchaseOrdersApi } from '../../../core/api/purchasing.api';
import { CATEGORY_LIMITS, FIELD_LENGTHS, PRICE_SCALE } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { AttributeDto, CategoryDto } from '../../../core/models/catalog.models';
import { PurchasableVariant } from '../../../core/models/purchasing.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { isBelowCost } from '../../../shared/utils/below-cost';
import { buildSku, skuPrefixFromName } from '../../../shared/utils/sku';

/** What the dialog hands back: the new item, with the cost the user typed for this purchase. */
export type QuickCreatedItem = PurchasableVariant;

/**
 * "No item has this code — add it now": the few fields an item needs to be bought and sold (name,
 * category, selling price, this purchase's cost), with the scanned code as its barcode. Its SKU is
 * built from the name and the attribute values typed (as on the product form — see shared/utils/sku),
 * or is the scanned code when there are none; typing a SKU of one's own stops that.
 * A category can be added on the spot, with its attributes (name + this item's value, e.g. Size =
 * 1 L); a chosen category that has attributes shows a value field for each. On save the item is
 * created with those values (so its labels show them) and handed back, ready to go onto the
 * purchase as a line.
 */

/** What an imported invoice row already says about an item that doesn't exist yet. */
export interface QuickProductPrefill { name?: string; cost?: number | null; barcode?: string; sku?: string }

/** One attribute typed for a new category: its name and this item's value. */
interface NewAttributeRow { label: string; value: string }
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
  /**
   * Fields known already (a row of an imported invoice): they replace the code as barcode/SKU
   * and fill in the name and this purchase's cost. Everything stays editable.
   */
  readonly prefill = input<QuickProductPrefill | null>(null);
  readonly created = output<QuickCreatedItem>();
  readonly closed = output<void>();

  readonly lengths = FIELD_LENGTHS;
  readonly maxAttributes = CATEGORY_LIMITS.maxAttributesOnCreate;
  readonly priceStep = 1 / 10 ** PRICE_SCALE;

  categories = signal<CategoryDto[]>([]);
  /** Typing a new category's name instead of choosing one. */
  addingCategory = signal(false);

  name = '';
  category = '';
  newCategory = '';
  price: number | null = null;
  cost: number | null = null;

  /** The selling price typed is below this purchase's cost (warns; saving stays allowed). */
  get belowCost(): boolean { return isBelowCost(this.price, this.cost); }
  barcode = '';
  sku = '';
  /** The user typed their own SKU (or the import gave one), so it is no longer built automatically. */
  private skuEdited = false;
  /** The SKU when no attribute value is filled in: the scanned code, or the import's SKU. */
  private fallbackSku = '';
  /** Attributes of the new category being typed (only while adding a category). */
  newAttributes: NewAttributeRow[] = [];
  /** This item's values for the chosen category's attributes, by attribute key. */
  values: Record<string, string> = {};

  saving = signal(false);
  /** Asking the server for a new internal barcode. */
  generating = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void {
    const prefill = this.prefill();
    if (prefill) {
      this.name = prefill.name?.trim() ?? '';
      this.cost = prefill.cost ?? null;
      this.barcode = prefill.barcode?.trim() ?? '';
      this.fallbackSku = prefill.sku?.trim() ?? '';
      // An imported SKU is the shop's own code for the item: keep it as typed.
      this.skuEdited = !!this.fallbackSku;
    } else {
      this.barcode = this.code().trim();
      this.fallbackSku = this.code().trim();
    }
    this.sku = this.fallbackSku;
    this.categoriesApi.list().subscribe({
      next: list => {
        this.categories.set(list);
        if (list.length === 1) this.category = list[0].name;
        if (!list.length) this.addingCategory.set(true);
        this.refreshSku();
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
    this.newAttributes = [];
    this.refreshSku();
  }

  /** The attributes of the chosen (existing) category, each of which gets a value field. */
  selectedAttributes(): AttributeDto[] {
    if (this.addingCategory()) return [];
    return this.categories().find(c => c.name === this.category)?.attributes ?? [];
  }

  addAttributeRow(): void {
    if (this.newAttributes.length < this.maxAttributes) this.newAttributes = [...this.newAttributes, { label: '', value: '' }];
  }

  removeAttributeRow(index: number): void {
    this.newAttributes = this.newAttributes.filter((_, i) => i !== index);
    this.refreshSku();
  }

  /** Typing a SKU keeps it; clearing the box hands it back to the automatic SKU. */
  onSkuInput(value: string): void {
    this.skuEdited = !!value.trim();
    if (!this.skuEdited) this.refreshSku();
  }

  /**
   * Builds the SKU from the item's name and the attribute values filled in (the new category's
   * rows, or the chosen category's fields, in their order): "بنطلون ميلتون" + L → "بنطلون-ميلتون-L".
   * With no value it is the scanned code, or the name alone when nothing was scanned. Leaves a SKU
   * the user typed alone.
   */
  refreshSku(): void {
    if (this.skuEdited) return;
    const values = this.attributeValuesInOrder();
    this.sku = values.length || !this.fallbackSku ? buildSku(skuPrefixFromName(this.name), values) : this.fallbackSku;
  }

  private attributeValuesInOrder(): string[] {
    const values = this.addingCategory()
      ? this.newAttributes.filter(r => r.label.trim()).map(r => r.value)
      : this.selectedAttributes().map(a => this.values[a.key] ?? '');
    return values.map(v => v.trim()).filter(Boolean);
  }

  save(): void {
    const problem = this.validate();
    if (problem) { this.error.set(this.transloco.translate(problem)); return; }
    this.error.set(null);
    this.saving.set(true);

    const newCategory = this.addingCategory() ? this.newCategory.trim() : '';
    const sku = this.sku.trim();
    const cost = this.cost ?? 0;
    const rows = this.newAttributes.map(r => ({ label: r.label.trim(), value: r.value.trim() })).filter(r => r.label);
    const category$ = newCategory ? this.createCategory(newCategory, rows) : of(this.category);

    category$.pipe(
      switchMap(name => this.productsApi.create({
        name: this.name.trim(), category: name, price: this.price ?? 0, cost, status: 'active',
        variants: [{
          sku, barcode: this.barcode.trim() || undefined, sellingPrice: this.price ?? 0, costPrice: cost,
          isPrimary: true, isActive: true, attributeValues: this.chosenValues(),
        }],
      })),
      switchMap(() => this.ordersApi.lookup(sku)),
    ).subscribe({
      next: item => { this.saving.set(false); this.created.emit({ ...item, costPrice: cost }); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /**
   * Creates the category with its attributes, then reads it back for the keys the server gave
   * them. From then on it is an ordinary chosen category (a retry won't create it again), and the
   * typed values sit under their keys.
   */
  private createCategory(name: string, rows: { label: string; value: string }[]) {
    return this.categoriesApi.create(name, rows.map(r => ({ label: r.label }))).pipe(
      switchMap(() => this.categoriesApi.list()),
      map(list => {
        const created = list.find(c => c.name.toLowerCase() === name.toLowerCase());
        this.categories.set(list);
        this.category = created?.name ?? name;
        this.values = {};
        for (const r of rows) {
          const key = created?.attributes.find(a => a.label === r.label)?.key;
          if (key && r.value) this.values[key] = r.value;
        }
        this.addingCategory.set(false);
        this.newAttributes = [];
        return this.category;
      }),
    );
  }

  /** The filled-in values for the chosen category's attributes. */
  private chosenValues(): Record<string, string> {
    const out: Record<string, string> = {};
    for (const a of this.selectedAttributes()) {
      const v = (this.values[a.key] ?? '').trim();
      if (v) out[a.key] = v;
    }
    return out;
  }

  /** The translation key of the first missing or invalid field, if any. */
  private validate(): string | null {
    if (!this.name.trim()) return 'purchases.quickCreate.errors.name';
    if (this.addingCategory() ? !this.newCategory.trim() : !this.category) return 'purchases.quickCreate.errors.category';
    if (this.addingCategory()) {
      if (this.newAttributes.some(r => !r.label.trim() && r.value.trim())) return 'purchases.quickCreate.errors.attributeName';
      const names = this.newAttributes.map(r => r.label.trim().toLowerCase()).filter(Boolean);
      if (new Set(names).size !== names.length) return 'purchases.quickCreate.errors.attributeDuplicate';
    }
    if (this.price === null || Number.isNaN(this.price) || this.price < 0) return 'purchases.quickCreate.errors.price';
    if (this.cost !== null && (Number.isNaN(this.cost) || this.cost < 0)) return 'purchases.quickCreate.errors.cost';
    if (!this.sku.trim()) return 'purchases.quickCreate.errors.sku';
    return null;
  }
}
