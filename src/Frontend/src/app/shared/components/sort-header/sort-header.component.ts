import { Component, computed, input, output } from '@angular/core';

/**
 * A column header that sorts its list (UX-02): `<th appSort="total" descFirst [sort]="sort()" (sortChange)="setSort($event)">`.
 * The server sorts, over every row. Clicks go one way, the other way, then back to the list's own
 * order; `descFirst` starts with the biggest or newest. The value is the API's: "total", "-total" or "".
 */
@Component({
  // eslint-disable-next-line @angular-eslint/component-selector
  selector: 'th[appSort]',
  standalone: true,
  host: { '[attr.aria-sort]': 'direction()' },
  template: `
    <button type="button" class="sort-btn" [class.on]="direction()" (click)="sortChange.emit(next())">
      <ng-content />
      <svg width="10" height="12" viewBox="0 0 10 12" fill="currentColor" aria-hidden="true">
        <path class="up" [class.dim]="direction() !== 'ascending'" d="M5 1l3.5 4h-7z"/>
        <path class="down" [class.dim]="direction() !== 'descending'" d="M5 11L1.5 7h7z"/>
      </svg>
    </button>`,
  styles: `
    .sort-btn {
      display: inline-flex; align-items: center; gap: 6px; padding: 4px 0; margin: -4px 0;
      background: none; border: 0; border-radius: 4px; color: inherit; font: inherit; letter-spacing: inherit;
      white-space: nowrap; cursor: pointer;
    }
    .sort-btn:hover, .sort-btn.on { color: var(--text-primary); }
    .sort-btn:focus-visible { outline: 2px solid var(--color-primary-light); outline-offset: 2px; }
    .dim { opacity: 0.35; }
  `,
})
export class SortHeaderComponent {
  /** The column's sort code in the API. */
  appSort = input.required<string>();
  /** How the list is sorted now. */
  sort = input.required<string>();
  descFirst = input(false, { transform: (v: boolean | string) => v !== false });
  sortChange = output<string>();

  readonly direction = computed(() =>
    this.sort() === this.appSort() ? 'ascending' : this.sort() === '-' + this.appSort() ? 'descending' : null);

  readonly next = computed(() => {
    const up = this.appSort(), down = '-' + up;
    const [first, second] = this.descFirst() ? [down, up] : [up, down];
    return this.sort() === first ? second : this.sort() === second ? '' : first;
  });
}
