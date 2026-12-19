import { SALES_PERIOD_DAYS } from '../../core/config/app-constants';
import { ReportRange } from '../../core/models/report.models';
import { addDays, daysBetween, firstOfMonth, startOfDayIn } from '../../core/time/zoned-date';

/** Period codes → `reports.periods.*`. Ranges are whole days in the report's zone, ending today. */
export const REPORT_PERIODS = ['today', 'week', 'month', 'thisMonth', 'custom'] as const;
export type ReportPeriod = typeof REPORT_PERIODS[number];

/**
 * Calendar days [first, afterLast), as `yyyy-MM-dd` dates. Which instants they cover depends on
 * the zone they're read in — the branch's, or the business's main zone for all branches
 * (`TimeZoneService.forStore`) — so a range is turned into instants only in `toReportRange`.
 */
export interface DayRange {
  first: string;
  afterLast: string;
}

/** The last `count` days, `today` (a date in the report's zone) included. */
export function lastDays(count: number, today: string): DayRange {
  const afterLast = addDays(today, 1);
  return { first: addDays(afterLast, -count), afterLast };
}

/**
 * The days a period covers, ending at `today` in the report's zone. `custom` uses the two date
 * inputs (both included); null while they are empty or the end is before the start.
 */
export function periodDays(period: ReportPeriod, today: string, custom?: { from: string; to: string }): DayRange | null {
  switch (period) {
    case 'today': return lastDays(SALES_PERIOD_DAYS.today, today);
    case 'week': return lastDays(SALES_PERIOD_DAYS.week, today);
    case 'month': return lastDays(SALES_PERIOD_DAYS.month, today);
    case 'thisMonth': return { first: firstOfMonth(today), afterLast: addDays(today, 1) };
    case 'custom': {
      if (!custom?.from || !custom.to) return null;
      const range = { first: custom.from, afterLast: addDays(custom.to, 1) };
      return daysBetween(range.first, range.afterLast) > 0 ? range : null;
    }
  }
}

/**
 * The API range for a set of days: the instants their first and last midnights fall at in `zone`
 * — the same zone the API groups the days in for that branch (or for all branches).
 */
export function toReportRange(days: DayRange, zone: string, storeId?: string): ReportRange {
  return {
    from: startOfDayIn(days.first, zone).toISOString(),
    to: startOfDayIn(days.afterLast, zone).toISOString(),
    storeId: storeId || undefined,
  };
}

/** Number of calendar days in a range. */
export function dayCount(days: DayRange): number {
  return daysBetween(days.first, days.afterLast);
}

/** The last day of a range (it ends the day before `afterLast`). */
export function lastDay(days: DayRange): string {
  return addDays(days.afterLast, -1);
}

/** Bar height for a chart, as a CSS percentage of the largest value (0 → a sliver, never negative). */
export function barHeight(value: number, max: number): string {
  if (max <= 0 || value <= 0) return '0%';
  return `${Math.round((value / max) * 100)}%`;
}
