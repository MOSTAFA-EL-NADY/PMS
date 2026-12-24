import { SortHeaderComponent } from '../../../shared/components/sort-header/sort-header.component';
import { injectListUrl } from '../../../core/url/list-url';
import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, signal, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../../shared/utils/dirty-guard';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { ProductsApi, CategoriesApi } from '../../../core/api/catalog.api';
import { StoresApi } from '../../../core/api/organization.api';
import { Store } from '../../../core/models/inventory.models';
import { ReportPagerComponent } from '../../reports/report-pager.component';
import {
  CategoryDto, PRICE_CHECK_BELOW_COST, ProductListItem, ProductMedia, SaveProductRequest, SaveVariantRequest,
} from '../../../core/models/catalog.models';
import { MediaSrcPipe } from '../../../shared/pipes/media-src.pipe';
import { AsyncPipe } from '@angular/common';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { ALL_FILTER, FIELD_LENGTHS, PAGE_SIZES, UI_TIMINGS, CATEGORY_LIMITS } from '../../../core/config/app-constants';
import { buildSku, legacySkuToken, SKU_SEPARATOR, skuPrefixFromName, skuToken, skuWords, uniqueSku } from '../../../shared/utils/sku';
import { isBelowCost } from '../../../shared/utils/below-cost';
import { AuthService } from '../../../core/auth/auth.service';
import { COST_VIEW_PERMISSION } from '../../../core/auth/screen-permissions';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { isCalendarDate, startOfDayIn } from '../../../core/time/zoned-date';
import { ProductListFilters } from '../../../core/api/catalog.api';
import { LabelScope, ProductLabelsDialogComponent } from './product-labels/product-labels-dialog.component';

/** One editable row in the variant table. */
interface VariantForm {
  id?: string;
  sku: string;
  barcode: string;
  costPrice: number;
  sellingPrice: number;
  isPrimary: boolean;
  isActive: boolean;
  attributeValues: Record<string, string>;
  /**
   * The SKU follows the row's attribute values (prefix + values) until the user types their own.
   * True for rows added in this form; saved variants keep the SKU they have.
   */
  skuAuto?: boolean;
}

interface ProductForm {
  id?: string;
  name: string;
  category: string;
  price: number;
  cost: number;
  status: 'active' | 'draft';
  variants: VariantForm[];
}

/** One axis of the generator, e.g. Size → [S, M, L]. */
interface MatrixAxis {
  key: string;
  label: string;
  /** Comma-separated values the user typed. */
  raw: string;
}


@Component({
  selector: 'app-products',
  standalone: true,
  imports: [LoadErrorComponent, SortHeaderComponent, FormsModule, TranslocoDirective, ReportPagerComponent, ...LOCALE_PIPES, MediaSrcPipe, AsyncPipe, DialogDirective, UnsavedHintComponent, ProductLabelsDialogComponent],
  templateUrl: './products.component.html',
  styleUrl: './products.component.scss'
})
export class ProductsComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);
  private url = injectListUrl();
  /** The list's order: a column's code, "-" first for descending, '' = the list's own (UX-02). */
  readonly sort = signal('');
  private destroyRef = inject(DestroyRef);
  private storesApi = inject(StoresApi);
  private auth = inject(AuthService);
  private zones = inject(TimeZoneService);

  /** Cost, margin and the below-cost warnings are only for users who may see cost. */
  readonly canSeeCost = this.auth.can(COST_VIEW_PERMISSION);
  /** Only items selling below their cost (filtered by the server). */
  belowCostOnly = false;
  /** How many active items sell below their cost, over the whole catalog (the server's count). */
  belowCostCount = signal<number | null>(null);

  /** Tenant currency code shown next to price inputs. */
  get currency(): string { return this.format.currency; }

  readonly allFilter = ALL_FILTER;
  readonly filterPillsMax = CATEGORY_LIMITS.filterPillsMax;
  readonly lengths = FIELD_LENGTHS;

  searchQuery = '';
  categoryFilter: string = ALL_FILTER;
  /** `ALL_FILTER`, `active` or `draft`. */
  statusFilter: string = ALL_FILTER;
  /** Branch the stock column follows ('' = every branch). */
  storeFilter = '';
  /** `yyyy-MM-dd` in the business's main zone: only items whose selling price changed since that day ('' = off). */
  priceChangedDay = '';
  /** The "print labels" dialog is open. */
  printingLabels = signal(false);
  showModal = false;
  editingProduct: ProductForm | null = null;
  /** Keeps the product dialog open on an outside click / Escape once the form was changed (images save on their own). */
  readonly guard = new DirtyGuard(() => this.editingProduct);

  /** The current page only. Search, filters and the total run on the server over every row. */
  products = signal<ProductListItem[]>([]);
  page = signal(1);
  total = signal(0);
  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZES.products)));
  /** Every branch, inactive included, as on the inventory page. */
  stores = signal<Store[]>([]);
  productCategories = signal<CategoryDto[]>([]);
  /** Set when the categories couldn't be loaded — shown instead of an empty filter/picker. */
  categoriesError = signal<string | null>(null);
  loading = signal(false);
  error = signal<string | null>(null);
  saving = signal(false);

  media = signal<ProductMedia[]>([]);
  mediaBusy = signal(false);
  mediaError = signal<string | null>(null);
  /** Image waiting for the user to confirm its deletion. */
  pendingImageDelete = signal<ProductMedia | null>(null);

  loadingDetail = signal(false);
  matrixError = signal<string | null>(null);
  /** Asking the server for a new internal barcode. */
  generatingBarcode = signal(false);
  showMatrix = false;
  axes: MatrixAxis[] = [];
  /** Root that generated SKUs are prefixed with. Editable — see deriveSkuPrefix(). */
  skuPrefix = '';
  /** The user typed their own prefix, so a name change no longer rewrites it. */
  private skuPrefixEdited = false;

  constructor(private productsApi: ProductsApi, private categoriesApi: CategoriesApi) {}

  private list$ = new Subject<number>();

  ngOnInit(): void {
    this.sort.set(this.url.sort(['name', 'sku', 'category', 'price', ...(this.canSeeCost ? ['cost'] : [])]));
    this.searchQuery = this.url.text('search');
    this.categoryFilter = this.url.text('category');
    this.statusFilter = this.url.oneOf('status', ['active', 'draft'] as const, ALL_FILTER);
    this.storeFilter = this.url.text('store');
    this.belowCostOnly = this.canSeeCost && this.url.flag('belowCost');
    const changedSince = this.url.text('changedSince');
    this.priceChangedDay = isCalendarDate(changedSince) && !Number.isNaN(Date.parse(changedSince)) ? changedSince : '';
    this.list$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        this.url.write({
          search: this.searchQuery.trim(), category: this.categoryFilter, status: this.statusFilter, store: this.storeFilter,
          belowCost: this.belowCostOnly, changedSince: this.priceChangedDay, sort: this.sort(), page,
        });
        return this.productsApi.list({
          ...this.listFilters(),
          storeId: this.storeFilter || undefined,
          sort: this.sort(),
          page,
          pageSize: PAGE_SIZES.products,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) { this.products.set([]); this.total.set(0); return; }
      // A page past the last one (an address saved before rows left the list): show the last.
      if (!result.items.length && result.page > 1) { this.list$.next(Math.max(1, Math.ceil(result.totalCount / PAGE_SIZES.products))); return; }
      this.products.set(result.items);
      this.total.set(result.totalCount);
      this.page.set(result.page);
    });

    this.loadCategories();
    this.loadProducts(this.url.page());
    this.storesApi.list(true).subscribe({
      next: s => {
        this.stores.set(s);
        // A branch in the address that isn't one of the tenant's falls back to every branch.
        if (this.storeFilter && !s.some(x => x.id === this.storeFilter)) this.setStore('');
      },
      error: () => this.stores.set([]),
    });
  }

  /** Reloads the table (and the below-cost count, which a save can change); after a save it stays on the same page. */
  loadProducts(page = this.page()) {
    this.list$.next(page);
    this.loadBelowCostCount();
  }

  loadBelowCostCount() {
    if (!this.canSeeCost) return;
    this.productsApi.belowCostCount().subscribe({
      next: count => this.belowCostCount.set(count),
      error: () => this.belowCostCount.set(null),
    });
  }

  toggleBelowCost() {
    this.belowCostOnly = !this.belowCostOnly;
    this.reloadList();
  }

  /** While typing: the price is below the cost (same rule as the server's flag). */
  isBelowCost(price: number | null | undefined, cost: number | null | undefined): boolean {
    return this.canSeeCost && isBelowCost(price, cost);
  }

  /** The SKUs (or a placeholder) of the form's sellable variants priced below their cost. */
  belowCostVariants(): string[] {
    if (!this.editingProduct) return [];
    return this.editingProduct.variants
      .filter(v => v.isActive && this.isBelowCost(v.sellingPrice, v.costPrice))
      .map(v => v.sku.trim() || this.transloco.translate('products.variant.thisVariant'));
  }

  /** The screen's filters as the server takes them (the branch apart: the label dialog picks its own). */
  listFilters(): Omit<ProductListFilters, 'storeId'> {
    return {
      search: this.searchQuery.trim() || undefined,
      category: this.categoryFilter === ALL_FILTER ? undefined : this.categoryFilter,
      status: this.statusFilter === ALL_FILTER ? undefined : this.statusFilter,
      priceCheck: this.belowCostOnly ? PRICE_CHECK_BELOW_COST : undefined,
      // The day starts at midnight in the business's main zone, not the computer's.
      priceChangedSince: this.priceChangedDay ? startOfDayIn(this.priceChangedDay, this.zones.main()).toISOString() : undefined,
    };
  }

  /** Which items "Print labels" takes: the price-change filter, other filters, or the whole catalog. */
  labelScope(): LabelScope {
    if (this.priceChangedDay) return 'changed';
    const f = this.listFilters();
    return f.search || f.category || f.status || f.priceCheck ? 'filtered' : 'all';
  }

  /** Branches whose stock a label count can follow (active ones only). */
  activeStores(): Store[] {
    return this.stores().filter(s => s.isActive);
  }

  setPriceChangedDay(day: string) {
    this.priceChangedDay = day || '';
    this.reloadList();
  }

  /** A column header was clicked: the server sorts every row, so the list starts again from page 1. */
  setSort(sort: string): void { this.sort.set(sort); this.reloadList(); }

  /** Search or a filter changed: back to the first page. */
  reloadList() { this.list$.next(1); }

  goToPage(page: number) {
    if (page >= 1 && page <= this.pageCount()) this.list$.next(page);
  }

  setCategory(category: string) {
    this.categoryFilter = category;
    this.reloadList();
  }

  setStore(storeId: string) {
    this.storeFilter = storeId;
    this.reloadList();
  }

  loadCategories() {
    this.categoriesError.set(null);
    this.categoriesApi.list().subscribe({
      next: cats => this.productCategories.set(cats),
      error: err => { this.productCategories.set([]); this.categoriesError.set(this.errors.message(err)); },
    });
  }

  get categories() {
    return [ALL_FILTER, ...this.productCategories().map(c => c.name)];
  }

  get selectableCategories() {
    return this.productCategories().map(c => c.name);
  }

  /**
   * The server's status (`inventory.status.*`): each branch against its own reorder point, the
   * same rule as the inventory page. Never worked out here from the total.
   */
  stockStatus(p: ProductListItem): 'unknown' | 'out' | 'low' | 'in-stock' {
    return p.stockStatus ?? 'unknown';
  }

  /** Across every branch: how many of them need stock, when that's only some of them. */
  storesNeedingStock(p: ProductListItem): number {
    if (this.storeFilter || p.storeCount <= 1) return 0;
    const needing = p.lowStoreCount + p.outStoreCount;
    return needing < p.storeCount ? needing : 0;
  }

  getCategoryAttributes(categoryName?: string) {
    if (!categoryName) return [];
    return this.productCategories().find(c => c.name === categoryName)?.attributes ?? [];
  }

  attributePairs(product: { attributeValues?: Record<string, string> }) {
    if (!product.attributeValues) return [];
    return Object.entries(product.attributeValues).filter(([, value]) => !!value);
  }

  onCategoryChange(categoryName: string) {
    if (!this.editingProduct) return;
    // Attribute axes are category-scoped, so a category switch invalidates the generator setup
    // and any attribute values the variants carried.
    this.buildAxes(categoryName);
    for (const variant of this.editingProduct.variants) {
      const next: Record<string, string> = {};
      for (const attribute of this.getCategoryAttributes(categoryName)) {
        next[attribute.key] = variant.attributeValues[attribute.key] ?? '';
      }
      variant.attributeValues = next;
    }
    this.refreshAutoSkus();
  }

  /** A new product's SKU prefix follows its name until the user types a prefix of their own. */
  onNameChange() {
    if (!this.editingProduct || this.editingProduct.id || this.skuPrefixEdited) return;
    this.skuPrefix = skuPrefixFromName(this.editingProduct.name);
    this.refreshAutoSkus();
  }

  onSkuPrefixInput() {
    this.skuPrefixEdited = true;
    this.refreshAutoSkus();
  }

  /** Typing a SKU takes the row off the automatic SKU; clearing it hands the row back. */
  onSkuInput(variant: VariantForm, value: string) {
    variant.skuAuto = !value.trim();
    if (variant.skuAuto) this.refreshAutoSkus();
  }

  /**
   * Rebuilds the SKU of every row still on the automatic SKU from the prefix and its attribute
   * values (in the category's attribute order), keeping it unique within the product. A row with
   * no values yet gets no SKU, so nothing half-built is saved.
   */
  refreshAutoSkus() {
    if (!this.editingProduct) return;
    const attributes = this.getCategoryAttributes(this.editingProduct.category);
    const variants = this.editingProduct.variants;
    for (const variant of variants) {
      if (!variant.skuAuto) continue;
      const values = attributes.map(a => (variant.attributeValues[a.key] ?? '').trim()).filter(Boolean);
      if (!values.length) { variant.sku = ''; continue; }
      const taken = new Set(variants.filter(v => v !== variant).map(v => v.sku.trim().toUpperCase()).filter(Boolean));
      variant.sku = uniqueSku(buildSku(this.skuPrefix, values), taken);
    }
  }

  openAdd() {
    const defaultCategory = this.selectableCategories[0] ?? '';
    this.editingProduct = {
      name: '', price: 0, cost: 0, status: 'active', category: defaultCategory,
      variants: [this.blankVariant(defaultCategory, true)],
    };
    this.buildAxes(defaultCategory);
    this.error.set(null);
    this.media.set([]);
    this.mediaError.set(null);
    this.showModal = true;
    this.guard.mark();
  }

  openEdit(p: ProductListItem) {
    // The grid row only carries the primary variant — load the full product for the matrix.
    this.error.set(null);
    this.mediaError.set(null);
    this.media.set([]);
    this.loadingDetail.set(true);
    this.showModal = true;
    this.editingProduct = {
      id: p.id, name: p.name, category: p.category,
      price: p.price, cost: p.cost ?? 0, status: p.status, variants: [],
    };
    this.guard.mark();

    this.productsApi.get(p.id).subscribe({
      next: detail => {
        this.editingProduct = {
          id: detail.id,
          name: detail.name,
          category: detail.category,
          price: detail.basePrice,
          cost: detail.baseCost,
          status: detail.status,
          variants: detail.variants.map(v => ({
            id: v.id,
            sku: v.sku,
            barcode: v.barcode ?? '',
            costPrice: v.costPrice,
            sellingPrice: v.sellingPrice,
            isPrimary: v.isPrimary,
            isActive: v.isActive,
            attributeValues: { ...(v.attributeValues ?? {}) },
          })),
        };
        if (!this.editingProduct.variants.length) {
          this.editingProduct.variants = [this.blankVariant(detail.category, true)];
        }
        this.buildAxes(detail.category);
        this.guard.mark();
        this.loadingDetail.set(false);
      },
      error: e => {
        this.loadingDetail.set(false);
        this.error.set(this.errors.message(e));
      },
    });

    this.loadMedia(p.id);
  }

  // ---- Variants ----

  private blankVariant(categoryName: string, isPrimary: boolean): VariantForm {
    const attributeValues: Record<string, string> = {};
    for (const attribute of this.getCategoryAttributes(categoryName)) attributeValues[attribute.key] = '';
    return { sku: '', barcode: '', costPrice: 0, sellingPrice: 0, isPrimary, isActive: true, attributeValues, skuAuto: true };
  }

  addVariant() {
    if (!this.editingProduct) return;
    const first = this.editingProduct.variants.length === 0;
    this.editingProduct.variants.push(this.blankVariant(this.editingProduct.category, first));
    this.refreshAutoSkus();
  }

  removeVariant(index: number) {
    if (!this.editingProduct) return;
    const [removed] = this.editingProduct.variants.splice(index, 1);
    // Never leave the product without a primary.
    if (removed?.isPrimary && this.editingProduct.variants.length) {
      this.editingProduct.variants[0].isPrimary = true;
    }
  }

  setPrimaryVariant(index: number) {
    if (!this.editingProduct) return;
    this.editingProduct.variants.forEach((v, i) => (v.isPrimary = i === index));
  }

  /**
   * Fills an empty barcode with the tenant's next internal EAN-13 (200…). Only the box changes:
   * nothing is saved until the product is, and typing or scanning a code stays the usual way.
   */
  generateBarcode(variant: VariantForm) {
    this.generatingBarcode.set(true);
    this.error.set(null);
    this.productsApi.generateInternalBarcode().subscribe({
      next: code => { this.generatingBarcode.set(false); variant.barcode = code; },
      error: e => { this.generatingBarcode.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  // ---- Matrix generator ----

  buildAxes(categoryName: string) {
    this.axes = this.getCategoryAttributes(categoryName).map(a => ({ key: a.key, label: a.label, raw: '' }));
    this.skuPrefix = this.deriveSkuPrefix();
    this.skuPrefixEdited = false;
    this.matrixError.set(null);
  }

  /**
   * Works out the stable part of an existing SKU by removing the tokens that come from the
   * variant's OWN attribute values.
   *
   * "ERPAPORA-EURA-POSTER-30-ML" (or, saved before words were separated, "ERPAPORA-EURAPOSTER-30ML")
   * on a variant whose attributes are Erpapora / Eura Poster / 30 ML is entirely made of its combination, so the prefix is empty and generated SKUs follow the
   * same pattern. Previously the whole SKU was used as the root, which appended a second
   * combination onto one that was already there.
   */
  private deriveSkuPrefix(): string {
    const first = this.editingProduct?.variants?.[0];
    if (!first?.sku?.trim()) {
      return skuPrefixFromName(this.editingProduct?.name ?? '');
    }

    // Each word of the variant's own values, and each value as SKUs saved before words were
    // separated wrote it ("EURAPOSTER"), so both kinds of SKU come apart the same way.
    const ownValues = Object.values(first.attributeValues ?? {});
    const ownTokens = new Set([
      ...ownValues.flatMap(v => skuWords(v)),
      ...ownValues.map(v => legacySkuToken(v)),
    ].filter(Boolean));

    return first.sku
      .split(SKU_SEPARATOR)
      .map(part => skuToken(part))
      .filter(part => part && !ownTokens.has(part))
      .join(SKU_SEPARATOR);
  }

  private axisValues(axis: MatrixAxis): string[] {
    // Accept the Arabic comma "،" (and the full-width "，") as well: it's what an Arabic or CJK
    // keyboard types, and the user shouldn't have to switch layouts to separate values.
    return [...new Set(axis.raw.split(/[,،，]/).map(v => v.trim()).filter(Boolean))];
  }

  get matrixPreviewCount(): number {
    const active = this.axes.map(a => this.axisValues(a)).filter(values => values.length > 0);
    return active.length ? active.reduce((total, values) => total * values.length, 1) : 0;
  }

  /**
   * Expands the filled-in axes into their cartesian product and appends one variant per
   * combination. Combinations that already exist on the product are skipped, so regenerating
   * after adding a value tops up the matrix instead of duplicating it.
   */
  generateMatrix() {
    if (!this.editingProduct) return;
    this.matrixError.set(null);

    const axes = this.axes
      .map(axis => ({ key: axis.key, values: this.axisValues(axis) }))
      .filter(axis => axis.values.length > 0);

    if (!axes.length) {
      this.matrixError.set(this.transloco.translate('products.matrix.needValues'));
      return;
    }

    let combos: Record<string, string>[] = [{}];
    for (const axis of axes) {
      combos = combos.flatMap(combo => axis.values.map(value => ({ ...combo, [axis.key]: value })));
    }

    const signature = (values: Record<string, string>) =>
      axes.map(a => `${a.key}=${(values[a.key] ?? '').toLowerCase()}`).join('|');
    const existing = new Set(this.editingProduct.variants.map(v => signature(v.attributeValues)));

    const added: VariantForm[] = [];
    const takenSkus = new Set(
      this.editingProduct.variants.map(v => v.sku.trim().toUpperCase()).filter(Boolean),
    );

    for (const combo of combos) {
      if (existing.has(signature(combo))) continue;
      const variant = this.blankVariant(this.editingProduct.category, false);
      variant.attributeValues = { ...variant.attributeValues, ...combo };

      // Never emit an SKU the product already uses — the backend rejects duplicates, and a
      // silently colliding row would only surface as an error on save.
      const sku = uniqueSku(this.suggestSku(this.skuPrefix, combo), takenSkus);
      takenSkus.add(sku.toUpperCase());
      variant.sku = sku;
      variant.costPrice = Number(this.editingProduct.cost) || 0;
      variant.sellingPrice = Number(this.editingProduct.price) || 0;
      added.push(variant);
      existing.add(signature(combo));
    }

    if (!added.length) {
      this.matrixError.set(this.transloco.translate('products.matrix.allExist'));
      return;
    }

    // Drop a single blank starter row rather than leaving an empty variant behind.
    const variants = this.editingProduct.variants.filter(v => v.sku.trim() || v.id);
    this.editingProduct.variants = [...variants, ...added];
    if (!this.editingProduct.variants.some(v => v.isPrimary)) {
      this.editingProduct.variants[0].isPrimary = true;
    }
  }

  /** "TSH" + {size:M, color:Navy Blue} -> "TSH-M-NAVY-BLUE". An empty prefix yields the combination alone. */
  private suggestSku(prefix: string, combo: Record<string, string>): string {
    return buildSku(prefix, Object.values(combo));
  }

  /** Live example so the prefix's effect is visible before generating. */
  get skuPreview(): string {
    const sample: Record<string, string> = {};
    for (const axis of this.axes) {
      const [first] = this.axisValues(axis);
      if (first) sample[axis.key] = first;
    }
    return Object.keys(sample).length ? this.suggestSku(this.skuPrefix, sample) : '';
  }

  /** Backdrop click or Escape: closes unless the form has unsaved changes. */
  dismissModal() { this.guard.dismiss(() => this.closeModal()); }

  closeModal() {
    this.pendingImageDelete.set(null);
    this.showModal = false;
    this.editingProduct = null;
    this.media.set([]);
    // Media edits change the grid thumbnail, so refresh even when the form itself wasn't saved.
    if (this.mediaChanged) { this.mediaChanged = false; this.loadProducts(); }
  }

  // ---- Media ----
  private mediaChanged = false;

  loadMedia(productId: string) {
    this.productsApi.media(productId).subscribe({
      next: images => this.media.set(images),
      error: () => this.media.set([]),
    });
  }

  onFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const productId = this.editingProduct?.id;
    if (!file || !productId) return;

    this.mediaBusy.set(true);
    this.mediaError.set(null);
    this.productsApi.uploadMedia(productId, file).subscribe({
      next: () => {
        this.mediaBusy.set(false);
        this.mediaChanged = true;
        input.value = '';           // let the same file be re-picked after a delete
        this.loadMedia(productId);
      },
      error: e => {
        this.mediaBusy.set(false);
        input.value = '';
        this.mediaError.set(this.errors.message(e));
      },
    });
  }

  makePrimary(image: ProductMedia) {
    if (image.isPrimary) return;
    this.mediaBusy.set(true);
    this.mediaError.set(null);
    this.productsApi.setPrimaryMedia(image.id).subscribe({
      next: () => { this.mediaBusy.set(false); this.mediaChanged = true; this.loadMedia(image.productId); },
      error: e => { this.mediaBusy.set(false); this.mediaError.set(this.errors.message(e)); },
    });
  }

  askRemoveImage(image: ProductMedia) {
    this.pendingImageDelete.set(image);
  }

  cancelRemoveImage() {
    this.pendingImageDelete.set(null);
  }

  removeImage(image: ProductMedia) {
    this.pendingImageDelete.set(null);
    this.mediaBusy.set(true);
    this.mediaError.set(null);
    this.productsApi.removeMedia(image.id).subscribe({
      next: () => { this.mediaBusy.set(false); this.mediaChanged = true; this.loadMedia(image.productId); },
      error: e => { this.mediaBusy.set(false); this.mediaError.set(this.errors.message(e)); },
    });
  }

  save() {
    if (!this.editingProduct) return;
    const form = this.editingProduct;

    const variants = form.variants.filter(v => v.sku.trim());
    if (!variants.length) {
      this.error.set(this.transloco.translate('products.validation.variantRequired'));
      return;
    }

    // Compared case-insensitively, but reported as the user typed it (not lowercased).
    const seen = new Set<string>();
    const duplicate = variants
      .map(v => v.sku.trim())
      .find(sku => {
        const key = sku.toLowerCase();
        if (seen.has(key)) return true;
        seen.add(key);
        return false;
      });
    if (duplicate) {
      this.error.set(this.transloco.translate('errors.PRODUCT.SKU_DUPLICATE_IN_REQUEST', { sku: duplicate }));
      return;
    }

    if (!variants.some(v => v.isPrimary && v.isActive)) {
      const fallback = variants.find(v => v.isActive) ?? variants[0];
      fallback.isPrimary = true;
    }

    const request: SaveProductRequest = {
      name: form.name,
      category: form.category,
      price: Number(form.price) || 0,
      cost: Number(form.cost) || 0,
      status: form.status,
      variants: variants.map<SaveVariantRequest>(v => ({
        id: v.id,
        sku: v.sku.trim(),
        barcode: v.barcode.trim() || undefined,
        costPrice: Number(v.costPrice) || 0,
        sellingPrice: Number(v.sellingPrice) || 0,
        isPrimary: v.isPrimary,
        isActive: v.isActive,
        attributeValues: v.attributeValues,
      })),
    };

    this.saving.set(true);
    this.error.set(null);
    const done = () => { this.saving.set(false); this.closeModal(); this.loadProducts(); };
    const fail = (err: any) => { this.saving.set(false); this.error.set(this.errors.message(err)); };

    if (form.id) {
      this.productsApi.update(form.id, request).subscribe({ next: done, error: fail });
    } else {
      this.productsApi.create(request).subscribe({ next: done, error: fail });
    }
  }
}
