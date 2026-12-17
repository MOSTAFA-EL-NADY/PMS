import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { encodeBarcode } from '../../barcode/barcode-encoder';

/** Bar height in modules; EAN guard bars run this many modules further down. */
const BAR_HEIGHT = 50;
const GUARD_EXTRA = 5;

/**
 * A barcode as an SVG (EAN-13 / UPC-A, else Code 128), drawn in the browser with no library — so
 * it prints the same offline. Draws nothing when the code can't be a barcode (e.g. an Arabic SKU).
 * Black on white whatever the theme: it is meant to be scanned.
 */
@Component({
  selector: 'app-barcode',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (encoded(); as e) {
      <svg class="barcode-svg" [attr.viewBox]="'0 0 ' + e.width + ' ' + height" preserveAspectRatio="none"
           shape-rendering="crispEdges" role="img" [attr.aria-label]="e.text" [attr.data-symbology]="e.symbology"
           xmlns="http://www.w3.org/2000/svg">
        <rect [attr.width]="e.width" [attr.height]="height" fill="#fff"/>
        @for (bar of e.bars; track $index) {
          <rect [attr.x]="bar[0]" y="0" [attr.width]="bar[1]" [attr.height]="e.guards.has($index) ? height : barHeight" fill="#000"/>
        }
      </svg>
    }
  `,
  styles: [':host { display: block; } .barcode-svg { display: block; width: 100%; height: 100%; }'],
})
export class BarcodeComponent {
  /** The code to draw. */
  value = input<string | null | undefined>();

  readonly barHeight = BAR_HEIGHT;
  readonly height = BAR_HEIGHT + GUARD_EXTRA;
  readonly encoded = computed(() => encodeBarcode(this.value()));
}
