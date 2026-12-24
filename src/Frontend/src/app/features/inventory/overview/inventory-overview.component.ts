import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, computed, input, output } from '@angular/core';
import { TranslocoDirective, TranslocoPipe } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { REPORTS } from '../../../core/config/app-constants';
import { InventoryBreakdown, InventoryOverview } from '../../../core/models/inventory.models';

/**
 * The numbers above the inventory table. Everything shown comes from the server's totals over all
 * the stock (`InventoryApi.overview`); nothing here is counted from the rows on screen.
 */
@Component({
  selector: 'app-inventory-overview',
  standalone: true,
  imports: [LoadErrorComponent, TranslocoDirective, TranslocoPipe, ...LOCALE_PIPES],
  templateUrl: './inventory-overview.component.html',
  styleUrl: './inventory-overview.component.scss',
})
export class InventoryOverviewComponent {
  overview = input<InventoryOverview | null>(null);
  loading = input(false);
  error = input<string | null>(null);
  /** True when the overview covers every store (per-store figures are shown then). */
  allStores = input(true);
  /** The table's status filter, so the low / out tiles show which one is on. */
  activeStatus = input<string>('');
  /** A low / out tile was pressed: the parent filters the table (pressing again clears it). */
  statusSelect = output<'low' | 'out'>();
  /** "Try again" after the figures failed to load. */
  retry = output<void>();

  /** Cost and profit as shares of the selling value, for the value bar (0 when there's nothing to sell). */
  readonly valueSplit = computed(() => {
    const v = this.overview()?.value;
    if (!v || v.retailValue <= 0) return null;
    const cost = Math.min(v.costValue, v.retailValue);
    return { cost: cost / v.retailValue * 100, profit: Math.max(v.potentialProfit, 0) / v.retailValue * 100 };
  });

  /** An amount too long for its figure at full size (it is shown smaller). */
  isLong(formatted: string | null): boolean {
    return (formatted?.length ?? 0) > REPORTS.longAmountChars;
  }

  /** Width of each category's bar: its selling value against the largest one. */
  share(row: InventoryBreakdown, rows: InventoryBreakdown[]): number {
    const max = Math.max(...rows.map(r => r.retailValue));
    return max > 0 ? row.retailValue / max * 100 : 0;
  }
}
