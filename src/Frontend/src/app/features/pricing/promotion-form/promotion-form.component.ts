import { Component, DestroyRef, OnInit, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { CategoriesApi, ProductsApi } from '../../../core/api/catalog.api';
import { PromotionsApi } from '../../../core/api/promotions.api';
import { FIELD_LENGTHS, PAGE_SIZES, PRICING_LIMITS, UI_TIMINGS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { CategoryDto } from '../../../core/models/catalog.models';
import {
  PROMOTION_SCOPES, PROMOTION_TYPES, Promotion, PromotionScopeCode, PromotionTarget, PromotionTypeCode, SavePromotionRequest,
} from '../../../core/models/pricing.models';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { addDays, dateIn, startOfDayIn, todayIn } from '../../../core/time/zoned-date';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../../shared/utils/dirty-guard';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';

/** The last day a promotion runs: its (exclusive) end is the next midnight in the business's main zone. */
export function lastDay(endsAt: string): string {
  return new Date(new Date(endsAt).getTime() - 1).toISOString();
}

/**
 * Add / edit a promotion. Dates are whole days in the user's time zone: it starts at the start date's
 * midnight and runs through the end date (sent as the next midnight, which the API treats as exclusive).
 */
@Component({
  selector: 'app-promotion-form',
  standalone: true,
  imports: [NumberStepperComponent, FormsModule, TranslocoDirective, DialogDirective, UnsavedHintComponent],
  templateUrl: './promotion-form.component.html',
  styleUrl: './promotion-form.component.scss',
})
export class PromotionFormComponent implements OnInit {
  private api = inject(PromotionsApi);
  private categoriesApi = inject(CategoriesApi);
  private productsApi = inject(ProductsApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private destroyRef = inject(DestroyRef);
  /** A promotion runs business-wide, so its days are the main zone's. */
  private zones = inject(TimeZoneService);

  /** The promotion to edit; `null` adds a new one. */
  promotion = input<Promotion | null>(null);
  saved = output<Promotion>();
  closed = output<void>();

  readonly types = PROMOTION_TYPES;
  readonly scopes = PROMOTION_SCOPES;
  readonly lengths = FIELD_LENGTHS;
  readonly limits = PRICING_LIMITS;

  name = '';
  type: PromotionTypeCode = 'percentage';
  value: number | null = null;
  buyQuantity: number | null = 2;
  getQuantity: number | null = 1;
  scope: PromotionScopeCode = 'all';
  startDate = todayIn(this.zones.main());
  endDate = '';
  isActive = true;

  categories = signal<CategoryDto[]>([]);
  /** The categories answered (so an empty list means "none yet", not "still loading"). */
  categoriesLoaded = signal(false);
  selectedCategories = new Set<string>();
  selectedProducts = signal<PromotionTarget[]>([]);
  productQuery = '';
  productResults = signal<PromotionTarget[]>([]);
  /** A search has answered for the current text (so "no products match" isn't shown while typing). */
  productSearched = signal(false);
  private productSearch$ = new Subject<string>();

  saving = signal(false);
  error = signal<string | null>(null);
  /** Keeps the dialog open on an outside click / Escape once something was changed. */
  readonly guard = new DirtyGuard(() => [
    this.name, this.type, this.value, this.buyQuantity, this.getQuantity, this.scope, this.startDate, this.endDate, this.isActive,
    [...this.selectedCategories].sort(), this.selectedProducts().map(p => p.id),
  ]);

  ngOnInit(): void {
    const p = this.promotion();
    if (p) {
      this.name = p.name;
      this.type = p.type;
      this.value = p.type === 'buyXGetY' ? null : p.value;
      this.buyQuantity = p.type === 'buyXGetY' ? p.buyQuantity : 2;
      this.getQuantity = p.type === 'buyXGetY' ? p.getQuantity : 1;
      this.scope = p.scope;
      this.startDate = dateIn(new Date(p.startsAt), this.zones.main());
      this.endDate = p.endsAt ? dateIn(new Date(lastDay(p.endsAt)), this.zones.main()) : '';
      this.isActive = p.isActive;
      p.categories.forEach(c => this.selectedCategories.add(c.id));
      this.selectedProducts.set([...p.products]);
    }
    this.guard.mark();
    this.categoriesApi.list().subscribe({
      next: c => { this.categories.set(c); this.categoriesLoaded.set(true); },
      error: e => this.error.set(this.errors.message(e)),
    });

    this.productSearch$.pipe(
      debounceTime(UI_TIMINGS.posSearchDebounceMs),
      switchMap(text => text
        ? this.productsApi.list({ search: text, pageSize: PAGE_SIZES.promotionPicker }).pipe(catchError(() => of(null)))
        : of(null)),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(page => {
      // The list has a row per variant; a promotion targets the product.
      const seen = new Set<string>();
      this.productSearched.set(page !== null);
      this.productResults.set((page?.items ?? [])
        .filter(i => !seen.has(i.id) && seen.add(i.id))
        .map(i => ({ id: i.id, name: i.name })));
    });
  }

  /** Backdrop click or Escape: closes unless there are unsaved changes. */
  dismiss(): void { this.guard.dismiss(() => this.closed.emit()); }

  onProductQuery(): void {
    this.productSearched.set(false);
    this.productSearch$.next(this.productQuery.trim());
  }

  /**
   * Arrow keys on the "applies to" radio group: Right/Down = next, Left/Up = previous — with Left and
   * Right swapped in right-to-left layouts, so the arrow points the way the choice moves.
   */
  onScopeKey(event: KeyboardEvent, index: number): void {
    const button = event.currentTarget as HTMLElement;
    const rtl = getComputedStyle(button).direction === 'rtl';
    const forward = rtl ? 'ArrowLeft' : 'ArrowRight';
    const backward = rtl ? 'ArrowRight' : 'ArrowLeft';
    const last = this.scopes.length - 1;
    let next: number;
    switch (event.key) {
      case forward: case 'ArrowDown': next = index === last ? 0 : index + 1; break;
      case backward: case 'ArrowUp': next = index === 0 ? last : index - 1; break;
      case 'Home': next = 0; break;
      case 'End': next = last; break;
      default: return;
    }
    event.preventDefault();
    this.scope = this.scopes[next];
    (button.parentElement?.children[next] as HTMLElement | undefined)?.focus();
  }

  toggleCategory(id: string): void {
    if (this.selectedCategories.has(id)) this.selectedCategories.delete(id);
    else this.selectedCategories.add(id);
  }

  addProduct(p: PromotionTarget): void {
    if (!this.selectedProducts().some(x => x.id === p.id)) this.selectedProducts.update(list => [...list, p]);
    this.productQuery = '';
    this.productResults.set([]);
  }

  removeProduct(id: string): void {
    this.selectedProducts.update(list => list.filter(x => x.id !== id));
  }

  isSelectedProduct(id: string): boolean {
    return this.selectedProducts().some(x => x.id === id);
  }

  save(): void {
    const problem = this.check();
    if (problem) { this.error.set(problem); return; }

    const zone = this.zones.main();
    const start = startOfDayIn(this.startDate, zone);
    const end = this.endDate ? startOfDayIn(addDays(this.endDate, 1), zone) : null;
    const bxgy = this.type === 'buyXGetY';
    const request: SavePromotionRequest = {
      name: this.name.trim(),
      type: this.type,
      value: bxgy ? 0 : this.value ?? 0,
      buyQuantity: bxgy ? this.buyQuantity ?? 0 : 0,
      getQuantity: bxgy ? this.getQuantity ?? 0 : 0,
      scope: this.scope,
      categoryIds: this.scope === 'categories' ? [...this.selectedCategories] : [],
      productIds: this.scope === 'products' ? this.selectedProducts().map(p => p.id) : [],
      startsAt: start.toISOString(),
      endsAt: end?.toISOString() ?? null,
      isActive: this.isActive,
    };
    const existing = this.promotion();
    this.saving.set(true);
    this.error.set(null);
    (existing ? this.api.update(existing.id, request) : this.api.create(request)).subscribe({
      next: p => { this.saving.set(false); this.saved.emit(p); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** Same rules as the API's validator, so most mistakes are caught before the round trip. */
  private check(): string | null {
    const tr = (key: string, params?: Record<string, unknown>) => this.transloco.translate(key, params);
    if (!this.name.trim()) return tr('pricing.form.nameRequired');
    if (this.type === 'percentage' && !(this.value && this.value > 0 && this.value < PRICING_LIMITS.maxPercent))
      return tr('errors.PROMOTION.INVALID_VALUE', { max: PRICING_LIMITS.maxPercent });
    if (this.type === 'fixed' && !(this.value && this.value > 0)) return tr('pricing.form.amountRequired');
    if (this.type === 'buyXGetY') {
      const ok = (n: number | null) => !!n && Number.isInteger(n) && n >= 1 && n <= PRICING_LIMITS.maxBuyGetQuantity;
      if (!ok(this.buyQuantity) || !ok(this.getQuantity)) return tr('errors.PROMOTION.INVALID_BUY_GET', { max: PRICING_LIMITS.maxBuyGetQuantity });
    }
    if (this.scope === 'categories' && !this.selectedCategories.size) return tr('pricing.form.chooseCategories');
    if (this.scope === 'products' && !this.selectedProducts().length) return tr('pricing.form.chooseProducts');
    if (!this.startDate) return tr('pricing.form.startRequired');
    if (this.endDate && this.endDate < this.startDate) return tr('errors.PROMOTION.INVALID_PERIOD');
    return null;
  }
}
