import { Component, DestroyRef, ElementRef, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Observable, Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { StoresApi } from '../../../core/api/organization.api';
import { PurchaseOrdersApi, SuppliersApi } from '../../../core/api/purchasing.api';
import { FIELD_LENGTHS, PRICE_SCALE, PURCHASE_LIMITS, UI_TIMINGS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { Store } from '../../../core/models/inventory.models';
import { PurchasableVariant, PurchaseOrder, SavePurchaseOrderRequest, Supplier } from '../../../core/models/purchasing.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { round2 } from '../../pos/state/sale-math';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';

interface EditorLine {
  variantId: string;
  productName: string;
  sku: string;
  quantity: number;
  unitCost: number;
}

/** Create or edit a draft purchase order: supplier, delivery store, expected date, notes and the items. */
@Component({
  selector: 'app-po-editor',
  standalone: true,
  imports: [NumberStepperComponent, FormsModule, RouterLink, TranslocoDirective, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './po-editor.component.html',
  styleUrl: './po-editor.component.scss'
})
export class PoEditorComponent implements OnInit {
  private ordersApi = inject(PurchaseOrdersApi);
  private suppliersApi = inject(SuppliersApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly lengths = FIELD_LENGTHS;
  readonly limits = PURCHASE_LIMITS;
  /** `step` of the unit-cost inputs (one unit of the last kept decimal). */
  readonly costStep = 1 / 10 ** PRICE_SCALE;

  /** Set when editing an existing draft. */
  orderId = signal<string | null>(null);
  orderNumber = signal<string | null>(null);
  loading = signal(false);
  loadError = signal<string | null>(null);

  suppliers = signal<Supplier[]>([]);
  stores = signal<Store[]>([]);

  supplierId = '';
  storeId = '';
  expectedDate = '';
  notes = '';
  lines = signal<EditorLine[]>([]);

  // ---- item picker ----
  itemSearch = '';
  results = signal<PurchasableVariant[]>([]);
  searching = signal(false);
  /** A failed item search, shown inside the picker's results (not with the form's errors). */
  searchError = signal<string | null>(null);
  private search$ = new Subject<string>();

  saving = signal(false);
  error = signal<string | null>(null);
  /** "Send this order to the supplier?" is open (after "Save and order"; ordered lines can't be edited). */
  confirmingOrder = signal(false);

  readonly total = computed(() => this.lines().reduce((sum, l) => sum + this.lineTotal(l), 0));
  readonly unitCount = computed(() => this.lines().reduce((sum, l) => sum + (l.quantity || 0), 0));

  ngOnInit(): void {
    this.suppliersApi.active().subscribe({ next: s => this.suppliers.set(s) });
    this.storesApi.list().subscribe({
      next: stores => {
        this.stores.set(stores);
        if (!this.storeId && stores.length === 1) this.storeId = stores[0].id;
      },
    });

    this.search$.pipe(
      debounceTime(UI_TIMINGS.posSearchDebounceMs),
      switchMap(term => {
        this.searchError.set(null);
        if (!term.trim()) return of(null);
        this.searching.set(true);
        return this.ordersApi.variants(term.trim()).pipe(catchError(e => { this.searchError.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.searching.set(false);
      this.results.set(result?.items ?? []);
    });

    const id = this.route.snapshot.paramMap.get('id');
    if (id) this.loadDraft(id);
  }

  private loadDraft(id: string): void {
    this.orderId.set(id);
    this.loading.set(true);
    this.ordersApi.get(id).subscribe({
      next: po => {
        this.loading.set(false);
        if (po.status !== 'Draft') { this.router.navigate(['/purchases', po.id]); return; }
        this.fill(po);
      },
      error: e => { this.loading.set(false); this.loadError.set(this.errors.message(e)); },
    });
  }

  private fill(po: PurchaseOrder): void {
    this.orderNumber.set(po.number);
    this.supplierId = po.supplierId;
    this.storeId = po.storeId;
    this.expectedDate = po.expectedDate ?? '';
    this.notes = po.notes ?? '';
    this.lines.set(po.lines.map(l => ({
      variantId: l.variantId, productName: l.productName, sku: l.sku, quantity: l.quantityOrdered, unitCost: l.unitCost,
    })));
  }

  onSearch(term: string): void {
    this.search$.next(term);
    if (!term.trim()) this.results.set([]);
  }

  /** Escape or a click outside closes the picker's results (and clears the search). */
  closePicker(): void {
    if (!this.itemSearch) return;
    this.itemSearch = '';
    this.onSearch('');
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    const picker = this.host.nativeElement.querySelector('.picker');
    if (picker && !picker.contains(event.target as Node)) this.closePicker();
  }

  /** Adds the item at its current cost — or one more unit if it's already on the order. */
  add(v: PurchasableVariant): void {
    const existing = this.lines().find(l => l.variantId === v.variantId);
    if (existing) {
      this.lines.update(lines => lines.map(l => l === existing ? { ...l, quantity: (l.quantity || 0) + 1 } : l));
    } else {
      this.lines.update(lines => [...lines, { variantId: v.variantId, productName: v.productName, sku: v.sku, quantity: 1, unitCost: v.costPrice }]);
    }
    this.itemSearch = '';
    this.results.set([]);
  }

  remove(line: EditorLine): void {
    this.lines.update(lines => lines.filter(l => l !== line));
  }

  /** Re-emits the lines after an in-place edit so totals recompute. */
  touch(): void {
    this.lines.update(lines => [...lines]);
  }

  lineTotal(l: EditorLine): number {
    return round2((l.quantity || 0) * (l.unitCost || 0));
  }

  /** The chosen supplier's name, for the order confirmation. */
  supplierName(): string {
    return this.suppliers().find(s => s.id === this.supplierId)?.name ?? '';
  }

  /** "Save and order": checks the form, then asks before sending — the lines are locked once ordered. */
  requestOrder(): void {
    const problem = this.validate();
    if (problem) { this.error.set(this.transloco.translate(problem)); return; }
    this.error.set(null);
    this.confirmingOrder.set(true);
  }

  placeOrder(): void {
    this.confirmingOrder.set(false);
    this.save(true);
  }

  /** Saves the draft; with `andSubmit`, also sends it to the supplier. */
  save(andSubmit: boolean): void {
    const problem = this.validate();
    if (problem) { this.error.set(this.transloco.translate(problem)); return; }

    const request: SavePurchaseOrderRequest = {
      supplierId: this.supplierId,
      storeId: this.storeId,
      expectedDate: this.expectedDate || null,
      notes: this.notes.trim() || undefined,
      lines: this.lines().map(l => ({ variantId: l.variantId, quantity: l.quantity, unitCost: l.unitCost })),
    };
    this.saving.set(true);
    this.error.set(null);

    const id = this.orderId();
    const saved$: Observable<PurchaseOrder> = id ? this.ordersApi.update(id, request) : this.ordersApi.create(request);
    saved$.pipe(
      switchMap(po => {
        // Keep the id: if submitting fails, a second click updates this draft instead of creating another.
        this.orderId.set(po.id);
        this.orderNumber.set(po.number);
        return andSubmit ? this.ordersApi.submit(po.id) : of(po);
      }),
    ).subscribe({
      next: po => { this.saving.set(false); this.router.navigate(['/purchases', po.id]); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** The translation key of the first problem a request would be refused for, if any. */
  private validate(): string | null {
    if (!this.supplierId) return 'purchases.editor.errors.supplierRequired';
    if (!this.storeId) return 'purchases.editor.errors.storeRequired';
    const lines = this.lines();
    if (!lines.length) return 'purchases.editor.errors.noLines';
    if (lines.length > this.limits.maxLinesPerOrder) return 'purchases.editor.errors.tooManyLines';
    if (lines.some(l => !Number.isInteger(l.quantity) || l.quantity < 1 || l.quantity > this.limits.maxLineQuantity))
      return 'purchases.editor.errors.quantity';
    if (lines.some(l => typeof l.unitCost !== 'number' || Number.isNaN(l.unitCost) || l.unitCost < 0))
      return 'purchases.editor.errors.cost';
    return null;
  }
}
