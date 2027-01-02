import { Component, computed, input } from '@angular/core';

/** One bar: its day, its height, and the words a screen reader reads for it. */
export interface ChartBar { key: string; value: number; label: string; }

/**
 * Bars for a run of days, oldest first (right to left in Arabic, as the page reads). No library:
 * plain elements scaled to the highest bar. Each bar carries its own label, and the list a title,
 * so the figures are there without the picture.
 */
@Component({
  selector: 'admin-bar-chart',
  template: `
    <ol class="bars" [attr.aria-label]="title()" [style.--count]="bars().length">
      @for (b of bars(); track b.key) {
        <li class="bar" [attr.aria-label]="b.label" [title]="b.label">
          <span class="fill" [class.zero]="b.value === 0" [style.block-size.%]="height(b.value)"></span>
        </li>
      }
    </ol>
    <div class="axis" aria-hidden="true"><span>{{ firstLabel() }}</span><span>{{ lastLabel() }}</span></div>`,
  styles: [`
    :host { display: block; }
    .bars { list-style: none; margin: 0; padding: 0; display: flex; align-items: flex-end; gap: 2px; block-size: 140px; }
    .bar { flex: 1 1 0; min-inline-size: 2px; block-size: 100%; display: flex; align-items: flex-end; }
    .fill { display: block; inline-size: 100%; min-block-size: 2px; border-radius: 3px 3px 0 0; background: var(--color-primary); opacity: .85; }
    .bar:hover .fill { opacity: 1; background: var(--color-primary-light); }
    .fill.zero { background: var(--border-default); opacity: 1; }
    .axis { display: flex; justify-content: space-between; margin-block-start: 8px; font-size: 12px; color: var(--text-muted); }
    @media (prefers-reduced-motion: no-preference) { .fill { transition: block-size .3s ease; } }`],
})
export class AdminBarChartComponent {
  readonly bars = input.required<ChartBar[]>();
  readonly title = input.required<string>();
  readonly firstLabel = input('');
  readonly lastLabel = input('');

  private readonly max = computed(() => Math.max(0, ...this.bars().map(b => b.value)));

  height(value: number): number {
    const max = this.max();
    return max === 0 ? 0 : (value / max) * 100;
  }
}
