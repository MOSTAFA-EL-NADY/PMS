import {
  ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, computed, inject, input, signal, viewChild,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { REPORTS } from '../../../core/config/app-constants';
import { LanguageService } from '../../../core/i18n/language.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { SalesTrendPoint } from '../../../core/models/report.models';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';

/** A y-axis from 0 to `top` in steps of `step`, `step` being 1, 2, 2.5 or 5 × a power of ten. */
export interface TrendScale { top: number; step: number; ticks: number[]; }

export function niceScale(max: number, tickCount: number): TrendScale {
  if (max <= 0) return { top: 1, step: 1, ticks: [0, 1] };
  const raw = max / tickCount;
  const magnitude = Math.pow(10, Math.floor(Math.log10(raw)));
  const r = raw / magnitude;
  const step = (r <= 1 ? 1 : r <= 2 ? 2 : r <= 2.5 ? 2.5 : r <= 5 ? 5 : 10) * magnitude;
  const top = step * Math.ceil(max / step);
  const ticks: number[] = [];
  for (let k = 0; k * step <= top + step / 2; k++) ticks.push(k * step);
  return { top, step, ticks };
}

interface PlacedLabel { index: number; text: string; start: number; }

/**
 * Net sales per day as bars, shared by the dashboard and the sales report.
 *
 * - A y-axis with a few round amounts and faint gridlines; a baseline, and days without sales drawn
 *   as a stub on it so they read as "nothing" rather than missing.
 * - Day labels are placed by measured width (the plot's size and the labels' font), so they never
 *   overlap at any screen size or language; positions are logical, so RTL just works.
 * - Hover, tap or focus a day for a tooltip with its date, amount and number of sales. The plot is
 *   one Tab stop; the arrow keys walk the days (following the reading direction), Home/End jump.
 * - Screen readers get a summary label, the focused day announced, and a hidden table of every day.
 */
@Component({
  selector: 'app-trend-chart',
  standalone: true,
  imports: [TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './trend-chart.component.html',
  styleUrl: './trend-chart.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TrendChartComponent {
  private format = inject(LocaleFormatService);
  private language = inject(LanguageService);

  /** One point per day, oldest first, no gaps (the API fills days without sales). */
  readonly points = input.required<SalesTrendPoint[]>();
  /** The chart's title, used in its spoken summary and the hidden table's caption. */
  readonly label = input.required<string>();
  /** Net sales over the range, from the server — never added up here from the rounded days. */
  readonly total = input.required<number>();

  private readonly plot = viewChild.required<ElementRef<HTMLElement>>('plot');
  private readonly axis = viewChild.required<ElementRef<HTMLElement>>('axis');

  /** Plot width in px and the labels' CSS font (a change re-measures the labels), kept current by a ResizeObserver. */
  private readonly width = signal(0);
  private readonly font = signal('');
  /** The day under the pointer or keyboard focus. */
  readonly active = signal<number | null>(null);

  readonly scale = computed(() =>
    niceScale(Math.max(0, ...this.points().map(p => p.netSales)), REPORTS.trendTickCount));
  readonly tickLabels = computed(() => {
    this.language.current();
    return this.scale().ticks.map(v => this.format.compactNumber(v));
  });
  readonly best = computed(() =>
    this.points().reduce<SalesTrendPoint | null>((b, p) => (!b || p.netSales > b.netSales ? p : b), null));

  /** The day labels to print and where: as many as fit with a gap between them, never more than the cap. */
  readonly labels = computed<PlacedLabel[]>(() => {
    this.language.current();
    const points = this.points(), width = this.width(), font = this.font();
    if (!points.length || !width || !font) return [];
    const texts = points.map(p => this.format.date(p.date, 'dayMonth'));
    const widths = measureLabels(this.axis().nativeElement, texts);
    const column = width / points.length;
    const gap = REPORTS.trendLabelGapPx;
    const place = (step: number): PlacedLabel[] | null => {
      const placed: PlacedLabel[] = [];
      let limit = Infinity;
      for (let i = points.length - 1; i >= 0; i -= step) {
        // Centred under its bar, but kept inside the plot.
        const start = Math.min(Math.max((i + 0.5) * column - widths[i] / 2, 0), width - widths[i]);
        if (start + widths[i] + gap > limit) return null;
        placed.unshift({ index: i, text: texts[i], start });
        limit = start;
      }
      return placed;
    };
    // Every n-th day counted back from the newest, so the latest date is always labelled and the
    // rest stay evenly spaced; n grows until they all fit (an edge label is pushed inwards).
    let step = Math.max(1,
      Math.ceil((Math.max(...widths) + gap) / column),
      Math.ceil(points.length / REPORTS.maxTrendLabels));
    let placed = place(step);
    while (!placed && step < points.length) placed = place(++step);
    return placed ?? [];
  });

  /** The tooltip's anchor: the middle of the active bar, or flush with an edge when it's close to one. */
  readonly tooltip = computed(() => {
    const i = this.active();
    const points = this.points();
    if (i === null || !points[i]) return null;
    const width = this.width();
    const centre = (i + 0.5) * (width / points.length);
    const align = centre < REPORTS.trendTooltipEdgePx ? 'start'
      : width - centre < REPORTS.trendTooltipEdgePx ? 'end' : 'centre';
    return { point: points[i], date: points[i].date, centre, align, height: this.height(points[i].netSales) };
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const plot = this.plot().nativeElement;
      const observer = new ResizeObserver(() => {
        this.width.set(plot.clientWidth);
        this.font.set(getComputedStyle(this.axis().nativeElement).font);
      });
      observer.observe(plot);
      destroyRef.onDestroy(() => observer.disconnect());
    });
  }

  /** Bar height as a % of the plot. */
  height(value: number): number {
    return value > 0 ? (value / this.scale().top) * 100 : 0;
  }

  tickPosition(tick: number): number {
    return (tick / this.scale().top) * 100;
  }

  /** The point's calendar day (`yyyy-MM-dd`; the locale pipe shows it as that day in every zone). */
  day(point: SalesTrendPoint): string {
    return point.date;
  }

  onPointer(event: PointerEvent): void {
    const column = (event.target as Element).closest<HTMLElement>('[data-index]');
    if (column) this.active.set(Number(column.dataset['index']));
  }

  /** A mouse leaving hides the tooltip; a tapped one stays until the next tap or focus moves away. */
  onPointerLeave(event: PointerEvent): void {
    if (event.pointerType === 'mouse' && document.activeElement !== this.plot().nativeElement) this.active.set(null);
  }

  onFocus(): void {
    if (this.active() === null && this.points().length) this.active.set(this.points().length - 1);
  }

  onKeydown(event: KeyboardEvent): void {
    const last = this.points().length - 1;
    if (last < 0) return;
    const current = this.active() ?? last;
    const forward = this.language.isRtl() ? 'ArrowLeft' : 'ArrowRight';
    const back = this.language.isRtl() ? 'ArrowRight' : 'ArrowLeft';
    let next: number | null;
    switch (event.key) {
      case forward: next = Math.min(last, current + 1); break;
      case back: next = Math.max(0, current - 1); break;
      case 'Home': next = 0; break;
      case 'End': next = last; break;
      case 'Escape': next = null; break;
      default: return;
    }
    event.preventDefault();
    this.active.set(next);
  }
}

/** Rendered widths of the labels, as the axis would draw them, in one layout pass. */
function measureLabels(axis: HTMLElement, texts: string[]): number[] {
  const probe = document.createElement('div');
  probe.style.cssText = 'position:absolute;visibility:hidden;inset-block-start:0;inset-inline-start:0';
  const spans = texts.map(text => {
    const span = document.createElement('span');
    span.className = 'chart-label';
    span.style.position = 'static';
    span.style.display = 'block';
    span.style.inlineSize = 'max-content';
    const bdi = document.createElement('bdi');
    bdi.textContent = text;
    span.appendChild(bdi);
    return probe.appendChild(span);
  });
  axis.appendChild(probe);
  const widths = spans.map(span => Math.ceil(span.getBoundingClientRect().width));
  probe.remove();
  return widths;
}
