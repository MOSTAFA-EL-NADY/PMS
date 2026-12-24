import { Component, DestroyRef, OnInit, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable, Subject, catchError, map, of, switchMap, tap } from 'rxjs';
import { TranslocoDirective } from '@jsverse/transloco';
import { ProductListFilters, ProductsApi } from '../../../../core/api/catalog.api';
import { ProductListItem } from '../../../../core/models/catalog.models';
import { Store } from '../../../../core/models/inventory.models';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { LabelLine, LabelPrintDialogComponent } from '../../../../shared/components/label-print/label-print-dialog.component';
import { LOCALE_PIPES } from '../../../../shared/pipes/locale-format.pipes';
import { LABEL_PRINTING } from '../../../../core/config/app-constants';

/** What the Products screen's filters select, for the line that says which items the labels are for. */
export type LabelScope = 'all' | 'filtered' | 'changed';

/**
 * "Print labels" from the Products screen: every item the screen's filters match (the server finds
 * them over the whole catalog, every page), one label per unit on hand at the branch picked here.
 * The typical use: a price changed, so the shelf labels of the stock already in the shop are reprinted.
 */
@Component({
  selector: 'app-product-labels-dialog',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, LabelPrintDialogComponent, ...LOCALE_PIPES],
  template: `
<ng-container *transloco="let t">
  <app-label-print-dialog [lines]="lines()" [title]="t('labels.fileTitle')" [loading]="loading()"
                          [error]="tooManyItems() !== null ? t('labels.tooManyItems', { count: (tooManyItems()! | appNumber), max: (maxItems | appNumber) }) : error()"
                          [subtitle]="t('labels.subtitleProducts')"
                          [emptyText]="noneInStock() ? t('labels.noneInStock') : t('labels.nothingToPrint')"
                          (closed)="closed.emit()">
    <div labelsFilters class="labels-scope">
      <div class="scope-line" data-testid="labels-scope">
        <span class="form-label">{{ t('labels.which') }}</span>
        @switch (scope()) {
          @case ('changed') { <span>{{ t('labels.scopeChanged', { date: (priceChangedDay() | appDate) }) }}</span> }
          @case ('filtered') { <span>{{ t('labels.scopeFiltered') }}</span> }
          @default { <span>{{ t('labels.scopeAll') }}</span> }
        }
      </div>
      <label class="scope-branch">
        <span class="form-label">{{ t('labels.branch') }}</span>
        <select class="form-select" data-testid="labels-store" [ngModel]="storeId()" (ngModelChange)="setStore($event)">
          @for (s of branches(); track s.id) {
            <option [value]="s.id">{{ s.name }}</option>
          }
        </select>
      </label>
    </div>
  </app-label-print-dialog>
</ng-container>`,
  styles: [`
    .labels-scope { display: flex; flex-wrap: wrap; align-items: flex-end; justify-content: space-between; gap: 12px; margin-block-end: 16px; }
    .scope-line { display: flex; flex-direction: column; gap: 4px; }
    .scope-branch { display: flex; flex-direction: column; gap: 4px; min-inline-size: 200px; }
  `],
})
export class ProductLabelsDialogComponent implements OnInit {
  private productsApi = inject(ProductsApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);

  /** The screen's filters, sent as they are (the branch is picked here). */
  readonly filters = input.required<Omit<ProductListFilters, 'storeId'>>();
  readonly scope = input<LabelScope>('all');
  /** The day of the "price changed since" filter, for the scope line. */
  readonly priceChangedDay = input('');
  /** Active branches to count the stock at; the first one is the default unless `initialStoreId` is set. */
  readonly branches = input.required<Store[]>();
  readonly initialStoreId = input('');
  readonly closed = output<void>();

  storeId = signal('');
  lines = signal<LabelLine[]>([]);
  readonly maxItems = LABEL_PRINTING.maxItems;
  /** The items in stock, when there are more than one print takes: a message instead of the list. */
  tooManyItems = signal<number | null>(null);
  /** Many items match, but none has a unit on hand at the branch. */
  noneInStock = signal(false);
  loading = signal(true);
  error = signal<string | null>(null);

  private load$ = new Subject<string>();

  ngOnInit(): void {
    this.load$.pipe(
      tap(() => { this.loading.set(true); this.error.set(null); this.tooManyItems.set(null); this.noneInStock.set(false); }),
      switchMap(storeId => this.linesFor(storeId).pipe(
        catchError(e => { this.error.set(this.errors.message(e)); return of([] as LabelLine[]); }),
      )),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(lines => { this.lines.set(lines); this.loading.set(false); });

    const branches = this.branches();
    const initial = branches.some(s => s.id === this.initialStoreId()) ? this.initialStoreId() : (branches[0]?.id ?? '');
    this.setStore(initial);
  }

  /**
   * The lines for the branch. The server counts first, so a set too large to print is refused before
   * anything is downloaded; a large catalog with few items in stock lists only those.
   */
  private linesFor(storeId: string): Observable<LabelLine[]> {
    const filters = { ...this.filters(), storeId: storeId || undefined };
    return this.productsApi.labelSummary(filters).pipe(
      switchMap(({ itemCount, inStockItemCount }) => {
        const inStockOnly = itemCount > this.maxItems;
        if (inStockOnly && inStockItemCount > this.maxItems) {
          this.tooManyItems.set(inStockItemCount);
          return of([] as LabelLine[]);
        }
        if (inStockOnly && inStockItemCount === 0) {
          this.noneInStock.set(true);
          return of([] as LabelLine[]);
        }
        return this.productsApi.listAll(filters, inStockOnly).pipe(map(items => items.map(toLine)));
      }),
    );
  }

  setStore(storeId: string): void {
    this.storeId.set(storeId);
    this.load$.next(storeId);
  }
}

/** One label per unit on hand at the branch (none for an item that is out there). */
function toLine(p: ProductListItem): LabelLine {
  return {
    id: p.variantId,
    name: p.name,
    attributes: Object.values(p.attributeValues ?? {}),
    sku: p.sku,
    barcode: p.barcode,
    price: p.price,
    previousPrice: p.previousPrice ?? null,
    count: Math.max(0, p.stock ?? 0),
  };
}
