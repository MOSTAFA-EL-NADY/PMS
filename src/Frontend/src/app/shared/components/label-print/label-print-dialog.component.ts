import { Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { LABEL_PRINTING } from '../../../core/config/app-constants';
import { BarcodeComponent } from '../barcode/barcode.component';
import { NumberStepperComponent } from '../number-stepper/number-stepper.component';
import { DialogDirective } from '../../directives/dialog.directive';
import { LOCALE_PIPES } from '../../pipes/locale-format.pipes';
import { encodeBarcode } from '../../barcode/barcode-encoder';
import { LABEL_CSS, LabelSize, labelFileTitle, printLabels, sheetsFor } from './label-sheet';

/** The label size chosen last, kept on this device (each shop has one kind of printer). */
const SIZE_KEY = 'pms.labelSize';

/** One item that can get shelf labels, with how many to print by default. */
export interface LabelLine {
  /** Unique within the list (a variant or an order line). */
  id: string;
  name: string;
  attributes: string[];
  sku: string;
  barcode?: string | null;
  /** The selling price printed on the label. */
  price: number;
  /** The price before its last change, shown beside the new one so the old label can be found. */
  previousPrice?: number | null;
  /** Labels suggested for this item (units received, or on hand at a branch); 0 skips it. */
  count: number;
}

interface LabelRow {
  line: LabelLine;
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
 * "Print labels": a suggested count per item (units received on a purchase order, or on hand at a
 * branch from the Products screen) that can be changed, 0 skips it, on a roll of 50 × 25 mm stickers
 * or an A4 sheet of 24. Each sticker has the item's name and options, its selling price and its
 * barcode — the SKU stands in where an item has no barcode. Printed through the browser, with nothing
 * loaded from the network. Whatever picks the items (a branch, say) is projected in as `[labelsFilters]`.
 */
@Component({
  selector: 'app-label-print-dialog',
  standalone: true,
  imports: [NgTemplateOutlet, FormsModule, TranslocoDirective, DialogDirective, NumberStepperComponent, BarcodeComponent, ...LOCALE_PIPES],
  templateUrl: './label-print-dialog.component.html',
  styleUrl: './label-print-dialog.component.scss',
  styles: [LABEL_CSS],
})
export class LabelPrintDialogComponent {
  private transloco = inject(TranslocoService);
  private injector = inject(Injector);

  readonly lines = input.required<LabelLine[]>();
  /** Shown in the print job's title (e.g. the order number). */
  readonly title = input('');
  /** Translated line under the title saying where the counts come from. */
  readonly subtitle = input('');
  /** Translated text for an empty list. */
  readonly emptyText = input('');
  /** The items are being loaded; the error, if they couldn't be. */
  readonly loading = input(false);
  readonly error = input<string | null>(null);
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

  constructor() {
    // A new list (another branch, say) starts again from its suggested counts.
    effect(() => {
      const lines = this.lines();
      untracked(() => this.rows.set(lines.map(line => ({ line, count: line.count }))));
    });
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
        printLabels(sheet, this.size(), labelFileTitle(this.title()), lang, document.documentElement.dir || 'ltr');
      }
      this.printJob.set(null);
    }, { injector: this.injector });
  }
}

/** The labels a row prints: a whole number of 0 or more (anything else typed counts as none). */
function labelCount(r: LabelRow): number {
  return Number.isInteger(r.count) && r.count > 0 ? r.count : 0;
}

function toItem(line: LabelLine): LabelItem {
  const code = line.barcode?.trim() || line.sku;
  return {
    name: line.name,
    attributes: (line.attributes ?? []).join(' / '),
    code,
    drawable: encodeBarcode(code) !== null,
    price: line.price,
  };
}

function readSize(): LabelSize {
  try { return localStorage.getItem(SIZE_KEY) === 'a4' ? 'a4' : 'roll'; } catch { return 'roll'; }
}
