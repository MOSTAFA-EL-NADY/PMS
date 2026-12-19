import { Component, DestroyRef, ElementRef, HostListener, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Observable, Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { StoresApi } from '../../../core/api/organization.api';
import { PurchaseOrdersApi, SuppliersApi } from '../../../core/api/purchasing.api';
import { FIELD_LENGTHS, PRICE_SCALE, PURCHASE_LIMITS, UI_TIMINGS } from '../../../core/config/app-constants';
import { ApiRequestError } from '../../../core/api/api.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { Store } from '../../../core/models/inventory.models';
import { PurchasableVariant, PurchaseOrder, SavePurchaseOrderRequest, Supplier } from '../../../core/models/purchasing.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { uuidv7 } from '../../../shared/utils/uuid';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { round2 } from '../../pos/state/sale-math';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';
import { QuickProductDialogComponent } from '../quick-product/quick-product-dialog.component';
import { InvoiceImport, InvoiceImportDialogComponent } from '../invoice-import/invoice-import-dialog.component';
import { ExistingLine } from '../invoice-import/import-rows';
import { isBelowCost } from '../../../shared/utils/below-cost';

/** What happens to an item's selling price when this invoice changes its cost. */
export type PriceChoice = 'keep' | 'suggested' | 'custom';

interface EditorLine {
  variantId: string;
  productName: string;
  sku: string;
  quantity: number;
  unitCost: number;
  /** The item's cost before this invoice — a different invoice cost offers a new selling price. */
  oldCost?: number;
  /** The item's selling price now. */
  currentPrice?: number;
  priceChoice?: PriceChoice;
  /** The selling price typed for "custom". */
  customPrice?: number | null;
}

/** A price kept to the precision the server stores (PRICE_SCALE decimals). */
function roundPrice(value: number): number {
  const factor = 10 ** PRICE_SCALE;
  return Math.round(value * factor) / factor;
}

/** The error a lookup gives when no item has the scanned code — the cue to create one. */
const ITEM_NOT_FOUND = 'PURCHASE.ITEM_NOT_FOUND';

/**
 * Create or edit a draft purchase order: supplier, delivery store, expected date, notes and the items.
 * On `/purchases/invoice` (route data `mode: 'invoice'`) it records a supplier's invoice instead:
 * the supplier's invoice number in place of the expected date, and "Save and receive", which
 * creates the order and receives it in full in one step. In both, items can be scanned (barcode or
 * SKU + Enter); a code no item has opens a short "new item" dialog and the item goes onto the list.
 */
@Component({
  selector: 'app-po-editor',
  standalone: true,
  imports: [NumberStepperComponent, FormsModule, RouterLink, TranslocoDirective, DialogDirective, QuickProductDialogComponent, InvoiceImportDialogComponent, ...LOCALE_PIPES],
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

  /** Recording a supplier's invoice (received on save) rather than a purchase order. */
  readonly invoiceMode = this.route.snapshot.data['mode'] === 'invoice';
  /** The invoice's id, made once so a retried save records it only once. */
  private readonly invoiceId = uuidv7();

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
  invoiceNumber = '';
  notes = '';
  lines = signal<EditorLine[]>([]);

  // ---- item picker ----
  itemSearch = '';
  results = signal<PurchasableVariant[]>([]);
  searching = signal(false);
  /** A failed item search, shown inside the picker's results (not with the form's errors). */
  searchError = signal<string | null>(null);
  private search$ = new Subject<string>();

  // ---- scanning ----
  scanCode = '';
  scanBusy = signal(false);
  /** What the last scan did, read out to screen readers ("added …"). */
  scanAnnouncement = signal('');
  scanError = signal<string | null>(null);
  /** The code the "new item" dialog is open for ('' = opened without a scan); null = closed. */
  quickCreateCode = signal<string | null>(null);
  private scanInput = viewChild<ElementRef<HTMLInputElement>>('scanInput');

  // ---- importing the supplier's invoice file (invoice only) ----
  importing = signal(false);
  /** The invoice's lines by item when the import opened (quantity and cost), to merge into. */
  importExisting = new Map<string, ExistingLine>();
  /** Supplier codes learned from imports, by lower-case code: saved with the invoice. */
  private learnedCodes = new Map<string, { variantId: string; code: string }>();
  /** The supplier the learned codes belong to. */
  private learnedFor = '';
  /** A note about the last import (lines added, or codes dropped when the supplier changed). */
  importNotice = signal<string | null>(null);

  saving = signal(false);
  error = signal<string | null>(null);
  /** "Send this order to the supplier?" is open (after "Save and order"; ordered lines can't be edited). */
  confirmingOrder = signal(false);
  /** "Receive this invoice?" is open (stock goes in and the total is owed; it can't be undone). */
  confirmingReceive = signal(false);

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
    // An invoice is filled by scanning: be ready for the first scan.
    if (this.invoiceMode) this.focusScan();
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
      this.lines.update(lines => [...lines, {
        variantId: v.variantId, productName: v.productName, sku: v.sku, quantity: 1, unitCost: v.costPrice,
        oldCost: v.costPrice, currentPrice: v.sellingPrice, priceChoice: 'keep', customPrice: null,
      }]);
    }
    this.itemSearch = '';
    this.results.set([]);
  }

  /** Enter in the scan box: the item with that barcode or SKU goes onto the list (or one more of it). */
  scan(): void {
    const code = this.scanCode.trim();
    if (!code || this.scanBusy()) return;
    this.scanBusy.set(true);
    this.scanError.set(null);
    this.ordersApi.lookup(code).subscribe({
      next: item => {
        this.scanBusy.set(false);
        this.scanCode = '';
        this.addScanned(item);
      },
      error: e => {
        this.scanBusy.set(false);
        if (e instanceof ApiRequestError && e.errors.some(x => x.code === ITEM_NOT_FOUND)) {
          this.scanCode = '';
          this.quickCreateCode.set(code);
        } else {
          this.scanError.set(this.errors.message(e));
        }
      },
    });
  }

  openQuickCreate(): void {
    this.quickCreateCode.set('');
  }

  onQuickCreated(item: PurchasableVariant): void {
    this.quickCreateCode.set(null);
    this.addScanned(item);
  }

  closeQuickCreate(): void {
    this.quickCreateCode.set(null);
    this.focusScan();
  }

  private addScanned(item: PurchasableVariant): void {
    this.add(item);
    const line = this.lines().find(l => l.variantId === item.variantId);
    this.scanAnnouncement.set(this.transloco.translate('purchases.scan.added', { name: item.productName, quantity: line?.quantity ?? 1 }));
    this.focusScan();
  }

  /**
   * Puts the cursor back in the scan box, unless the user has moved on to another field meanwhile
   * (a scan can answer while they type a cost), so their typing never lands in the scan box.
   */
  private focusScan(): void {
    setTimeout(() => {
      const box = this.scanInput()?.nativeElement;
      const active = document.activeElement;
      const typingElsewhere = active !== box
        && (active instanceof HTMLInputElement || active instanceof HTMLSelectElement || active instanceof HTMLTextAreaElement);
      if (!typingElsewhere) box?.focus();
    });
  }

  remove(line: EditorLine): void {
    this.lines.update(lines => lines.filter(l => l !== line));
  }

  /** The import needs the supplier: its own item codes are matched first. */
  openImport(): void {
    if (!this.supplierId) { this.error.set(this.transloco.translate('purchases.import.needSupplier')); return; }
    this.error.set(null);
    this.importNotice.set(null);
    // The lines can't change while the dialog is open: one snapshot for it to merge into.
    this.importExisting = new Map(this.lines().map(l => [l.variantId, { quantity: l.quantity || 0, unitCost: l.unitCost || 0 }]));
    this.importing.set(true);
  }

  /**
   * Adds the imported lines: an item already on the invoice gets the file's units and the cost
   * chosen in the import; a new item comes in at the file's cost (which may offer a new price).
   */
  onImported(result: InvoiceImport): void {
    this.importing.set(false);
    const byId = new Map(result.lines.map(l => [l.item.variantId, l]));
    const merged = this.lines().map(l => {
      const add = byId.get(l.variantId);
      if (!add) return l;
      byId.delete(l.variantId);
      return { ...l, quantity: (l.quantity || 0) + add.quantity, unitCost: add.unitCost };
    });
    const added = [...byId.values()].map(l => ({
      variantId: l.item.variantId, productName: l.item.productName, sku: l.item.sku, quantity: l.quantity, unitCost: l.unitCost,
      oldCost: l.item.costPrice, currentPrice: l.item.sellingPrice, priceChoice: 'keep' as PriceChoice, customPrice: null,
    }));
    this.lines.set([...merged, ...added]);
    if (this.learnedFor !== this.supplierId) this.learnedCodes.clear();
    this.learnedFor = this.supplierId;
    for (const c of result.codes) this.learnedCodes.set(c.code.toLowerCase(), c);
    const message = this.transloco.translate('purchases.import.added', { count: result.lines.length, file: result.fileName });
    this.importNotice.set(message);
    this.scanAnnouncement.set(message);
  }

  /** Codes learned from an import belong to its supplier: another supplier drops them. */
  onSupplierChange(): void {
    if (this.learnedCodes.size && this.supplierId !== this.learnedFor) {
      this.learnedCodes.clear();
      this.importNotice.set(this.transloco.translate('purchases.import.codesCleared'));
    }
  }

  /** The learned codes still naming an item on the invoice (a removed line takes its code with it). */
  private supplierItemCodes(): { variantId: string; code: string }[] {
    if (this.learnedFor !== this.supplierId) return [];
    const onInvoice = new Set(this.lines().map(l => l.variantId));
    return [...this.learnedCodes.values()].filter(c => onInvoice.has(c.variantId));
  }

  /** Re-emits the lines after an in-place edit so totals recompute. */
  touch(): void {
    this.lines.update(lines => [...lines]);
  }

  // ---- new selling price when the cost changes (invoice only) ----

  /** On an invoice, a cost different from the item's current one offers a new selling price. */
  costChanged(l: EditorLine): boolean {
    if (!this.invoiceMode || l.oldCost === undefined || l.currentPrice === undefined) return false;
    if (typeof l.unitCost !== 'number' || Number.isNaN(l.unitCost)) return false;
    return roundPrice(l.unitCost) !== roundPrice(l.oldCost);
  }

  /**
   * The selling price that keeps the item's current margin ratio: price × new cost ÷ old cost,
   * to the cent. None when the old cost was 0 (no ratio to keep).
   */
  suggestedPrice(l: EditorLine): number | null {
    if (!l.oldCost || l.oldCost <= 0 || !l.currentPrice || l.currentPrice <= 0) return null;
    const price = round2(l.unitCost * l.currentPrice / l.oldCost);
    return price > 0 ? price : null;
  }

  /** The selling price this line will set when the invoice is saved; null = leave it as it is. */
  newPrice(l: EditorLine): number | null {
    if (!this.costChanged(l)) return null;
    switch (l.priceChoice) {
      case 'suggested': return this.suggestedPrice(l);
      case 'custom': return typeof l.customPrice === 'number' && !Number.isNaN(l.customPrice) ? roundPrice(l.customPrice) : null;
      default: return null;
    }
  }

  /** The selling price the item will have after this invoice (new or unchanged). */
  priceAfter(l: EditorLine): number {
    return this.newPrice(l) ?? l.currentPrice ?? 0;
  }

  /**
   * Bought at more than the item sells for, where the price choice doesn't already say so (it only
   * shows when an invoice changes the cost): the price that stays is below this unit cost.
   */
  buysAbovePrice(l: EditorLine): boolean {
    return !this.sellsBelowCost(l) && l.currentPrice !== undefined && isBelowCost(this.priceAfter(l), l.unitCost);
  }

  /** The item would sell for less than it now costs. */
  sellsBelowCost(l: EditorLine): boolean {
    return this.costChanged(l) && (l.unitCost || 0) > 0 && this.priceAfter(l) < l.unitCost;
  }

  setPriceChoice(l: EditorLine, choice: PriceChoice): void {
    l.priceChoice = choice;
    if (choice === 'custom' && (l.customPrice === null || l.customPrice === undefined))
      l.customPrice = this.suggestedPrice(l) ?? l.currentPrice ?? null;
    this.touch();
  }

  /** The new selling prices the invoice will set. */
  readonly priceUpdates = computed(() => this.lines()
    .map(l => ({ variantId: l.variantId, sellingPrice: this.newPrice(l) }))
    .filter((u): u is { variantId: string; sellingPrice: number } => u.sellingPrice !== null && u.sellingPrice !== this.lines().find(l => l.variantId === u.variantId)?.currentPrice));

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

  /** "Save and receive" on an invoice: checks the form, then asks — stock goes in and can't be taken back. */
  requestReceive(): void {
    const problem = this.validate();
    if (problem) { this.error.set(this.transloco.translate(problem)); return; }
    this.error.set(null);
    this.confirmingReceive.set(true);
  }

  /** Records the supplier's invoice: the order is created and received in full in one step. */
  receiveInvoice(): void {
    this.confirmingReceive.set(false);
    this.saving.set(true);
    this.error.set(null);
    this.ordersApi.recordInvoice({
      id: this.invoiceId,
      supplierId: this.supplierId,
      storeId: this.storeId,
      supplierInvoiceNumber: this.invoiceNumber.trim() || undefined,
      notes: this.notes.trim() || undefined,
      lines: this.lines().map(l => ({ variantId: l.variantId, quantity: l.quantity, unitCost: l.unitCost })),
      priceUpdates: this.priceUpdates(),
      supplierItemCodes: this.supplierItemCodes(),
    }).subscribe({
      next: po => { this.saving.set(false); this.router.navigate(['/purchases', po.id]); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** The chosen store's name, for the invoice confirmation. */
  storeName(): string {
    return this.stores().find(s => s.id === this.storeId)?.name ?? '';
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
    if (lines.some(l => this.costChanged(l) && l.priceChoice === 'custom' && !((this.newPrice(l) ?? 0) > 0)))
      return 'purchases.editor.errors.newPrice';
    return null;
  }
}
