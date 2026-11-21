import { SALES_PERIOD_DAYS } from '../../core/config/app-constants';
import { ReportRange } from '../../core/models/report.models';

/** Period codes → `reports.periods.*`. Ranges are whole local days, ending today. */
export const REPORT_PERIODS = ['today', 'week', 'month', 'thisMonth', 'custom'] as const;
export type ReportPeriod = typeof REPORT_PERIODS[number];

/** Local calendar days [first, afterLast): both are local midnights. */
export interface DayRange {
  first: Date;
  afterLast: Date;
}

function startOfDay(date: Date): Date {
  const d = new Date(date);
  d.setHours(0, 0, 0, 0);
  return d;
}

function addDays(date: Date, days: number): Date {
  const d = new Date(date);
  d.setDate(d.getDate() + days);
  return d;
}

/** `yyyy-MM-dd` (an API DateOnly or a date input) as local midnight — `new Date(iso)` would read it as UTC. */
export function parseLocalDate(iso: string): Date {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d);
}

/** Local `yyyy-MM-dd`, for `<input type="date">`. */
export function toDateInput(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** The last `count` days, today included. */
export function lastDays(count: number, today = new Date()): DayRange {
  const afterLast = addDays(startOfDay(today), 1);
  return { first: addDays(afterLast, -count), afterLast };
}

/**
 * The days a period covers. `custom` uses the two date inputs (both included); null while they
 * are empty or the end is before the start.
 */
export function periodDays(period: ReportPeriod, custom?: { from: string; to: string }, today = new Date()): DayRange | null {
  switch (period) {
    case 'today': return lastDays(SALES_PERIOD_DAYS.today, today);
    case 'week': return lastDays(SALES_PERIOD_DAYS.week, today);
    case 'month': return lastDays(SALES_PERIOD_DAYS.month, today);
    case 'thisMonth': {
      const first = new Date(today.getFullYear(), today.getMonth(), 1);
      return { first, afterLast: addDays(startOfDay(today), 1) };
    }
    case 'custom': {
      if (!custom?.from || !custom.to) return null;
      const first = parseLocalDate(custom.from);
      const afterLast = addDays(parseLocalDate(custom.to), 1);
      return afterLast > first ? { first, afterLast } : null;
    }
  }
}

/** The API range for a set of local days: UTC instants of the two local midnights. */
export function toReportRange(days: DayRange, storeId?: string): ReportRange {
  return { from: days.first.toISOString(), to: days.afterLast.toISOString(), storeId: storeId || undefined };
}

/** Number of calendar days in a range (DST-safe: counts dates, not 24-hour blocks). */
export function dayCount(days: DayRange): number {
  let count = 0;
  for (let d = new Date(days.first); d < days.afterLast; d = addDays(d, 1)) count++;
  return count;
}

/** Change from `previous` to `current` in percent; null when there is nothing to compare with. */
export function percentChange(current: number, previous: number): number | null {
  if (!previous) return null;
  return ((current - previous) / Math.abs(previous)) * 100;
}

/** Bar height for a chart, as a CSS percentage of the largest value (0 → a sliver, never negative). */
export function barHeight(value: number, max: number): string {
  if (max <= 0 || value <= 0) return '0%';
  return `${Math.round((value / max) * 100)}%`;
}
