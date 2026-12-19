import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { PurchaseOrdersApi } from '../../../core/api/purchasing.api';
import { INVOICE_IMPORT, PRICE_SCALE, PURCHASE_LIMITS, UI_TIMINGS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LanguageService } from '../../../core/i18n/language.service';
import { PurchasableVariant } from '../../../core/models/purchasing.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { isolate } from '../../../shared/utils/bidi';
import { round2 } from '../../pos/state/sale-math';
import { QuickProductDialogComponent, QuickProductPrefill } from '../quick-product/quick-product-dialog.component';
import { decodeCsv, parseCsv } from './csv-reader';
import {
  CODE_FIELDS, ColumnMap, CostConflict, EMPTY_MAP, ExistingLine, FileRow, IMPORT_FIELDS, ImportField, ImportResult,
  REQUIRED_FIELDS, ReviewRow, RowStatus, assignItem, buildRows, costConflicts, guessColumns, headerKey, importResult,
  isUsable, mapProblem, pendingCount, rowCodes, rowStatus, toReviewRows,
} from './import-rows';
import { downloadTemplate } from './import-template';
import { WorkbookError, readXlsx } from './xlsx-reader';

type Step = 1 | 2 | 3;
type Filter = 'all' | 'attention' | 'matched' | 'notFound' | 'inactive' | 'duplicate' | 'invalid' | 'skipped';

/** Statuses each filter chip shows. */
const FILTER_STATUSES: Record<Exclude<Filter, 'all'>, RowStatus[]> = {
  attention: ['notFound', 'inactive', 'duplicate', 'invalid'],
  matched: ['matched', 'picked', 'created'],
  notFound: ['notFound'],
  inactive: ['inactive'],
  duplicate: ['duplicate'],
  invalid: ['invalid'],
  skipped: ['skipped'],
};
const FILTERS: Filter[] = ['all', 'attention', 'matched', 'notFound', 'inactive', 'duplicate', 'invalid', 'skipped'];

/** The choice for an item in the file at several costs: one of its costs, or the weighted average. */
interface CostOption { id: string; cost: number; quantity: number; onInvoice: boolean; average: boolean }

/** What the dialog hands the editor. */
export interface InvoiceImport extends ImportResult { fileName: string }

/**
 * Import a supplier's invoice file (.xlsx or .csv, read in the browser) into the invoice editor in
 * three steps: choose which column holds what, review every row (matched by the supplier's own
 * code, the barcode or the SKU; find, create or skip the rest; choose the cost of an item that
 * appears at two costs), then add the lines. The supplier codes of rows matched by hand are
 * learned when the invoice is saved.
 */
@Component({
  selector: 'app-invoice-import-dialog',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, DialogDirective, QuickProductDialogComponent, ...LOCALE_PIPES],
  templateUrl: './invoice-import-dialog.component.html',
  styleUrl: './invoice-import-dialog.component.scss',
})
export class InvoiceImportDialogComponent implements OnInit {
  private ordersApi = inject(PurchaseOrdersApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private language = inject(LanguageService);
  /** User data inside a translated sentence keeps its own direction (see shared/utils/bidi.ts). */
  protected readonly isolate = isolate;
  private destroyRef = inject(DestroyRef);

  readonly supplierId = input.required<string>();
  /** Items on the invoice already, by variant id: an imported row of one merges into its line. */
  readonly existing = input<Map<string, ExistingLine>>(new Map());
  readonly imported = output<InvoiceImport>();
  readonly closed = output<void>();

  readonly limits = INVOICE_IMPORT;
  readonly maxMb = INVOICE_IMPORT.maxFileBytes / (1024 * 1024);
  readonly maxLines = PURCHASE_LIMITS.maxLinesPerOrder;
  readonly maxQuantity = PURCHASE_LIMITS.maxLineQuantity;
  readonly fields = IMPORT_FIELDS;
  readonly filters = FILTERS;

  step = signal<Step>(1);
  busy = signal(false);
  error = signal<string | null>(null);

  // ---- step 1: file and columns ----
  fileName = signal('');
  sheetName = signal('');
  private table = signal<string[][]>([]);
  private rowNumbers: number[] = [];
  hasHeader = signal(true);
  map = signal<ColumnMap>({ ...EMPTY_MAP });
  dragging = signal(false);

  readonly columnCount = computed(() => this.table().reduce((n, r) => Math.max(n, r.length), 0));
  readonly columnIndexes = computed(() => Array.from({ length: this.columnCount() }, (_, i) => i));
  readonly headers = computed(() => this.hasHeader() ? this.table()[0] ?? [] : []);
  readonly preview = computed(() => this.table().slice(this.hasHeader() ? 1 : 0, (this.hasHeader() ? 1 : 0) + INVOICE_IMPORT.previewRows));
  readonly dataRowCount = computed(() => Math.max(0, this.table().length - (this.hasHeader() ? 1 : 0)));
  readonly mappedColumns = computed(() => new Set(IMPORT_FIELDS.map(f => this.map()[f]).filter(i => i >= 0)));

  // ---- step 2: review ----
  rows = signal<ReviewRow[]>([]);
  filter = signal<Filter>('all');
  /** Unit cost chosen for an item in the file at several costs, by variant id. */
  chosen = signal<Map<string, number>>(new Map());
  /** Option picked in each conflict's radio group, by variant id. */
  chosenOption = signal<Map<string, string>>(new Map());

  readonly conflicts = computed(() => costConflicts(this.rows(), this.existing(), PRICE_SCALE));
  private readonly conflictIds = computed(() => new Set(this.conflicts().map(c => c.variantId)));
  readonly statuses = computed(() => this.rows().map(r => rowStatus(r, this.conflictIds())));
  readonly counts = computed(() => {
    const counts = Object.fromEntries(FILTERS.map(f => [f, 0])) as Record<Filter, number>;
    counts.all = this.rows().length;
    for (const status of this.statuses())
      for (const f of FILTERS) if (f !== 'all' && FILTER_STATUSES[f].includes(status)) counts[f]++;
    return counts;
  });
  readonly visibleRows = computed(() => {
    const f = this.filter();
    const statuses = this.statuses();
    return f === 'all' ? this.rows() : this.rows().filter(r => FILTER_STATUSES[f].includes(statuses[r.index]));
  });
  /** The first usable row of each conflicted item carries the cost choice under it. */
  readonly conflictAt = computed(() => {
    const at = new Map<number, CostConflict>();
    for (const c of this.conflicts()) {
      const first = this.rows().find(r => isUsable(r) && r.item!.variantId === c.variantId);
      if (first) at.set(first.index, c);
    }
    return at;
  });
  readonly pending = computed(() => pendingCount(this.rows(), this.conflicts(), this.chosen()));

  // ---- find an item for a row ----
  searchRow = signal<number | null>(null);
  searchTerm = '';
  results = signal<PurchasableVariant[]>([]);
  searching = signal(false);
  private search$ = new Subject<string>();

  // ---- new item for a row ----
  createRow = signal<number | null>(null);
  createPrefill = signal<QuickProductPrefill | null>(null);

  // ---- step 3: add ----
  readonly result = computed(() => importResult(this.rows(), this.chosen()));
  readonly units = computed(() => this.result().lines.reduce((n, l) => n + l.quantity, 0));
  readonly total = computed(() => this.result().lines.reduce((sum, l) => sum + round2(l.quantity * l.unitCost), 0));
  readonly mergedCount = computed(() => this.result().lines.filter(l => this.existing().has(l.item.variantId)).length);
  readonly lineCountAfter = computed(() => this.existing().size + this.result().lines.length - this.mergedCount());
  readonly skippedCount = computed(() => this.rows().filter(r => r.skipped).length);
  readonly codeNames = computed(() => {
    const names = new Map(this.result().lines.map(l => [l.item.variantId, l.item.productName]));
    return this.result().codes.map(c => ({ code: c.code, name: names.get(c.variantId) ?? '' }));
  });

  ngOnInit(): void {
    this.search$.pipe(
      debounceTime(UI_TIMINGS.posSearchDebounceMs),
      switchMap(term => {
        if (!term.trim()) return of(null);
        this.searching.set(true);
        return this.ordersApi.variants(term.trim()).pipe(catchError(() => of(null)));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(page => {
      this.searching.set(false);
      this.results.set(page?.items ?? []);
    });
  }

  close(): void {
    this.closed.emit();
  }

  // ======================================================== step 1

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(true);
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) void this.readFile(file);
  }

  onFileChosen(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';   // choosing the same file again still fires `change`
    if (file) void this.readFile(file);
  }

  /** Reads the file into a table, checking its type, size and row count first. */
  async readFile(file: File): Promise<void> {
    this.error.set(null);
    const extension = file.name.toLowerCase().split('.').pop();
    if (extension !== 'xlsx' && extension !== 'csv') return this.fail('purchases.import.errors.fileType');
    if (file.size > INVOICE_IMPORT.maxFileBytes) return this.fail('purchases.import.errors.fileTooLarge', { mb: this.maxMb });

    this.busy.set(true);
    try {
      const bytes = new Uint8Array(await file.arrayBuffer());
      const sheet = extension === 'csv'
        ? { name: '', ...parseCsv(decodeCsv(bytes), INVOICE_IMPORT.maxRows + 1) }
        : readXlsx(bytes, INVOICE_IMPORT.maxUnzippedBytes, INVOICE_IMPORT.maxRows + 1);
      if (!sheet.rows.length) return this.fail('purchases.import.errors.empty');
      // One header row on top of the limit is allowed.
      if (sheet.rows.length > INVOICE_IMPORT.maxRows + 1) return this.fail('purchases.import.errors.tooManyRows', { max: INVOICE_IMPORT.maxRows });

      this.fileName.set(file.name);
      this.sheetName.set(sheet.name);
      this.rowNumbers = sheet.rowNumbers;
      this.table.set(sheet.rows);
      this.hasHeader.set(true);
      this.map.set(this.initialMap(sheet.rows[0] ?? []));
    } catch (e) {
      const reason = e instanceof WorkbookError ? e.reason : 'unreadable';
      this.fail(`purchases.import.errors.${reason}`, { mb: INVOICE_IMPORT.maxUnzippedBytes / (1024 * 1024) });
    } finally {
      this.busy.set(false);
    }
  }

  private fail(key: string, params?: Record<string, unknown>): void {
    this.error.set(this.transloco.translate(key, params));
  }

  /** The columns last chosen for this supplier when the headers still match, else a guess from them. */
  private initialMap(headers: string[]): ColumnMap {
    const guess = guessColumns(headers);
    try {
      const saved = JSON.parse(localStorage.getItem(INVOICE_IMPORT.mappingStorageKey + this.supplierId()) ?? 'null') as Partial<Record<ImportField, string>> | null;
      if (!saved) return guess;
      const keys = headers.map(headerKey);
      const map: ColumnMap = { ...EMPTY_MAP };
      for (const field of IMPORT_FIELDS) {
        const index = saved[field] ? keys.indexOf(saved[field]!) : -1;
        map[field] = index;
      }
      return mapProblem(map) === null ? map : guess;
    } catch {
      return guess;
    }
  }

  private rememberMap(): void {
    if (!this.hasHeader()) return;
    const keys = this.headers().map(headerKey);
    const saved: Partial<Record<ImportField, string>> = {};
    for (const field of IMPORT_FIELDS) if (this.map()[field] >= 0) saved[field] = keys[this.map()[field]];
    try { localStorage.setItem(INVOICE_IMPORT.mappingStorageKey + this.supplierId(), JSON.stringify(saved)); } catch { /* private mode */ }
  }

  setColumn(field: ImportField, value: string | number): void {
    this.map.update(m => ({ ...m, [field]: Number(value) }));
    this.error.set(null);
  }

  toggleHeader(value: boolean): void {
    this.hasHeader.set(value);
    // Without a header row, column names can't be guessed: keep what was chosen.
    if (value) this.map.set(guessColumns(this.table()[0] ?? []));
  }

  isRequired(field: ImportField): boolean {
    return REQUIRED_FIELDS.includes(field);
  }

  isCode(field: ImportField): boolean {
    return CODE_FIELDS.includes(field);
  }

  /** "Column 3 — Qty" (the column's number, and its name when there is a header row). */
  columnLabel(index: number): string {
    const header = this.headers()[index];
    const label = this.transloco.translate('purchases.import.columns.column', { n: index + 1 });
    return header ? `${label}: ${header}` : label;
  }

  /** Step 1 → 2: reads the rows through the chosen columns and asks the server to match them. */
  matchRows(): void {
    const problem = mapProblem(this.map());
    if (problem) return this.fail(problem);
    const fileRows: FileRow[] = buildRows(this.table(), this.rowNumbers, this.map(), this.hasHeader(), {
      maxQuantity: PURCHASE_LIMITS.maxLineQuantity, costScale: PRICE_SCALE, maxCodeLength: INVOICE_IMPORT.maxCodeLength,
    });
    if (!fileRows.length) return this.fail('purchases.import.errors.noDataRows');
    if (fileRows.length > INVOICE_IMPORT.maxRows) return this.fail('purchases.import.errors.tooManyRows', { max: INVOICE_IMPORT.maxRows });
    this.rememberMap();

    // Rows without any code can't be matched: they come back "not found".
    const asked = fileRows.map((r, i) => ({ i, codes: rowCodes(r) })).filter(x => x.codes !== null);
    this.busy.set(true);
    this.error.set(null);
    const match$ = asked.length ? this.ordersApi.matchImport(this.supplierId(), asked.map(x => x.codes!)) : of([]);
    match$.subscribe({
      next: results => {
        const matches = fileRows.map(() => null as (typeof results)[number] | null);
        asked.forEach((x, k) => matches[x.i] = results[k] ?? null);
        this.rows.set(toReviewRows(fileRows, matches));
        this.chosen.set(new Map());
        this.chosenOption.set(new Map());
        this.busy.set(false);
        this.filter.set(this.counts().attention > 0 ? 'attention' : 'all');
        this.step.set(2);
      },
      error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  // ======================================================== step 2

  status(row: ReviewRow): RowStatus {
    return this.statuses()[row.index];
  }

  /** The chip text: how a matched row was found, or its status. */
  statusLabel(row: ReviewRow): string {
    const status = this.status(row);
    if (status === 'matched' && row.source) return this.transloco.translate(`purchases.import.matchedBy.${row.source}`);
    return this.transloco.translate(`purchases.import.status.${status}`);
  }

  /** The code shown for a row: the supplier's own, else the barcode, else the SKU. */
  rowCode(row: ReviewRow): string {
    return row.supplierCode || row.barcode || row.sku;
  }

  setFilter(f: Filter): void {
    this.filter.set(f);
  }

  skip(row: ReviewRow, skipped: boolean): void {
    this.rows.update(rows => rows.map(r => r.index === row.index ? { ...r, skipped } : r));
    if (this.searchRow() === row.index) this.closeSearch();
  }

  openSearch(row: ReviewRow): void {
    this.searchRow.set(row.index);
    this.searchTerm = row.name || this.rowCode(row);
    this.results.set([]);
    this.search$.next(this.searchTerm);
  }

  onSearch(term: string): void {
    this.search$.next(term);
  }

  closeSearch(): void {
    this.searchRow.set(null);
    this.searchTerm = '';
    this.results.set([]);
  }

  pick(row: ReviewRow, item: PurchasableVariant): void {
    this.rows.update(rows => assignItem(rows, row.index, item, 'picked'));
    this.closeSearch();
  }

  openCreate(row: ReviewRow): void {
    this.closeSearch();
    this.createPrefill.set({
      name: row.name,
      cost: row.unitCost,
      barcode: row.barcode,
      sku: row.sku || row.supplierCode,
    });
    this.createRow.set(row.index);
  }

  onCreated(item: PurchasableVariant): void {
    const index = this.createRow();
    this.createRow.set(null);
    if (index !== null) this.rows.update(rows => assignItem(rows, index, item, 'created'));
  }

  closeCreate(): void {
    this.createRow.set(null);
  }

  /** The cost options of an item in the file at several costs. */
  costOptions(c: CostConflict): CostOption[] {
    const hasExisting = this.existing().has(c.variantId);
    const options: CostOption[] = c.costs.map((cost, i) => ({
      id: `cost-${i}`, cost, quantity: c.quantities[i], onInvoice: hasExisting && i === 0, average: false,
    }));
    options.push({ id: 'average', cost: c.average, quantity: c.quantity, onInvoice: false, average: true });
    return options;
  }

  choose(c: CostConflict, option: CostOption): void {
    this.chosen.update(m => new Map(m).set(c.variantId, option.cost));
    this.chosenOption.update(m => new Map(m).set(c.variantId, option.id));
  }

  /** Step 2 → 3 once every row is decided. Drops choices for items no longer in conflict. */
  toSummary(): void {
    if (this.pending() > 0) return;
    const ids = this.conflictIds();
    this.chosen.update(m => new Map([...m].filter(([id]) => ids.has(id))));
    this.step.set(3);
  }

  // ======================================================== step 3

  add(): void {
    if (this.lineCountAfter() > this.maxLines || !this.result().lines.length) return;
    this.imported.emit({ ...this.result(), fileName: this.fileName() });
  }

  async downloadTemplate(): Promise<void> {
    const headers = IMPORT_FIELDS.map(f => this.transloco.translate(`purchases.import.fields.${f}`));
    try {
      await downloadTemplate(headers, this.transloco.translate('purchases.import.templateSheet'), this.language.isRtl(this.language.current()));
    } catch (e) {
      this.error.set(this.errors.message(e));
    }
  }
}
