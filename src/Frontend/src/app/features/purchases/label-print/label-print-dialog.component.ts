import { Component, ElementRef, Injector, OnInit, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { LABEL_PRINTING } from '../../../core/config/app-constants';
import { PurchaseOrderLine } from '../../../core/models/purchasing.models';
import { BarcodeComponent } from '../../../shared/components/barcode/barcode.component';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { encodeBarcode } from '../../../shared/barcode/barcode-encoder';
import { LABEL_CSS, LabelSize, printLabels, sheetsFor } from './label-sheet';

/** The label size chosen last, kept on this device (each shop has one kind of printer). */
const SIZE_KEY = 'pms.labelSize';

interface LabelRow {
  line: PurchaseOrderLine;
  /** How many stickers to print for this item (0 = none). */
  count: number;
}

/** One sticker to draw. */
interface LabelItem {
  name: string;
  attributes: string;
  /** What the bars encode: the barcode, else the SKU. */
  code: string;
  /** The code can be drawn as bars (an Arabic SKU, say, can't). */
  drawable: boolean;
  price: number;
}

/**
 * "Print labels" after a purchase is received: a sticker per unit received by default (the count
 * of each item can be changed, 0 skips it), on a roll of 50 × 25 mm stickers or an A4 sheet of 24.
 * Each sticker has the item's name and options, its selling price and its barcode — the SKU stands
 * in where an item has no barcode. Printed through the browser, with nothing loaded from the network.
 */
@Component({
  selector: 'app-label-print-dialog',
  standalone: true,
  imports: [NgTemplateOutlet, FormsModule, TranslocoDirective, DialogDirective, NumberStepperComponent, BarcodeComponent, ...LOCALE_PIPES],
  templateUrl: './label-print-dialog.component.html',
  styleUrl: './label-print-dialog.component.scss',
  styles: [LABEL_CSS],
})
export class LabelPrintDialogComponent implements OnInit {
  private transloco = inject(TranslocoService);
  private injector = inject(Injector);

  readonly lines = input.required<PurchaseOrderLine[]>();
  /** Shown in the print job's title (e.g. the order number). */
  readonly title = input('');
  readonly closed = output<void>();

  readonly max = LABEL_PRINTING.maxPerPrint;
  readonly perSheet = LABEL_PRINTING.a4.columns * LABEL_PRINTING.a4.rows;

  rows = signal<LabelRow[]>([]);
  size = signal<LabelSize>(readSize());
  /** The stickers being printed right now (rendered once, copied to the print frame, then dropped). */
  printJob = signal<LabelItem[] | null>(null);
  private sheet = viewChild<ElementRef<HTMLElement>>('sheet');

  readonly total = computed(() => this.rows().reduce((sum, r) => sum + labelCount(r), 0));
  readonly sheets = computed(() => sheetsFor(this.total()));
  readonly tooMany = computed(() => this.total() > this.max);
  /** Items that will print with their SKU because they have no barcode. */
  readonly withoutBarcode = computed(() => this.rows().filter(r => labelCount(r) > 0 && !r.line.barcode?.trim()).length);
  /** The first item that will print, shown as a true-size preview. */
  readonly preview = computed(() => {
    const row = this.rows().find(r => labelCount(r) > 0);
    return row ? toItem(row.line) : null;
  });

  ngOnInit(): void {
    this.rows.set(this.lines()
      .filter(l => l.quantityReceived > 0)
      .map(line => ({ line, count: line.quantityReceived })));
  }

  setSize(size: LabelSize): void {
    this.size.set(size);
    try { localStorage.setItem(SIZE_KEY, size); } catch { /* storage unavailable */ }
  }

  /** Re-emits the rows after a count is edited so the totals recompute. */
  touch(): void {
    this.rows.update(rows => [...rows]);
  }

  print(): void {
    if (!this.total() || this.tooMany()) return;
    const items = this.rows().flatMap(r => Array.from({ length: labelCount(r) }, () => toItem(r.line)));
    this.printJob.set(items);
    afterNextRender(() => {
      const sheet = this.sheet()?.nativeElement;
      if (sheet) {
        const lang = this.transloco.getActiveLang();
        printLabels(sheet, this.size(), this.transloco.translate('purchases.labels.printTitle', { order: this.title() }),
          lang, document.documentElement.dir || 'ltr');
      }
      this.printJob.set(null);
    }, { injector: this.injector });
  }
}

/** The labels a row prints: a whole number of 0 or more (anything else typed counts as none). */
function labelCount(r: LabelRow): number {
  return Number.isInteger(r.count) && r.count > 0 ? r.count : 0;
}

function toItem(line: PurchaseOrderLine): LabelItem {
  const code = line.barcode?.trim() || line.sku;
  return {
    name: line.productName,
    attributes: (line.attributes ?? []).join(' / '),
    code,
    drawable: encodeBarcode(code) !== null,
    price: line.sellingPrice,
  };
}

function readSize(): LabelSize {
  try { return localStorage.getItem(SIZE_KEY) === 'a4' ? 'a4' : 'roll'; } catch { return 'roll'; }
}
