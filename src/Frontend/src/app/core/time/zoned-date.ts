/**
 * Calendar dates in an IANA time zone, worked out with `Intl` so they don't depend on the zone of
 * the computer the browser runs on. Dates are `yyyy-MM-dd` strings (the API's DateOnly); the only
 * instants are the zone midnights a report range starts and ends at.
 */

const partsFormatters = new Map<string, Intl.DateTimeFormat>();

function partsFormatter(zone: string): Intl.DateTimeFormat {
  let f = partsFormatters.get(zone);
  if (!f) {
    f = new Intl.DateTimeFormat('en-US', {
      timeZone: zone, hourCycle: 'h23',
      year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit',
    });
    partsFormatters.set(zone, f);
  }
  return f;
}

/** Wall-clock fields of an instant in a zone. */
function wallClock(instant: Date, zone: string): { y: number; m: number; d: number; h: number; min: number; s: number } {
  const parts: Record<string, number> = {};
  for (const p of partsFormatter(zone).formatToParts(instant)) if (p.type !== 'literal') parts[p.type] = Number(p.value);
  return { y: parts['year'], m: parts['month'], d: parts['day'], h: parts['hour'] % 24, min: parts['minute'], s: parts['second'] };
}

/** How far the zone's wall clock is ahead of UTC at an instant, in milliseconds. */
function offsetMs(instant: Date, zone: string): number {
  const w = wallClock(instant, zone);
  return Date.UTC(w.y, w.m - 1, w.d, w.h, w.min, w.s) - (instant.getTime() - instant.getUTCMilliseconds());
}

const pad = (n: number) => String(n).padStart(2, '0');

function fromParts(y: number, m: number, d: number): string {
  return `${String(y).padStart(4, '0')}-${pad(m)}-${pad(d)}`;
}

function toParts(iso: string): [number, number, number] {
  const [y, m, d] = iso.split('-').map(Number);
  return [y, m, d];
}

/** An instant's wall-clock fields in a zone (month 1–12). */
export function wallClockIn(instant: Date, zone: string): { year: number; month: number; day: number; hour: number; minute: number } {
  const w = wallClock(instant, zone);
  return { year: w.y, month: w.m, day: w.d, hour: w.h, minute: w.min };
}

/** The calendar date of an instant in a zone. */
export function dateIn(instant: Date, zone: string): string {
  const w = wallClock(instant, zone);
  return fromParts(w.y, w.m, w.d);
}

/** Today's date in a zone. */
export function todayIn(zone: string, now: Date = new Date()): string {
  return dateIn(now, zone);
}

/** The instant a calendar date starts in a zone (its local midnight), daylight saving included. */
export function startOfDayIn(iso: string, zone: string): Date {
  const [y, m, d] = toParts(iso);
  const utcMidnight = Date.UTC(y, m - 1, d);
  // Two passes: the offset at the guess can differ from the one at the answer around a DST change.
  let instant = utcMidnight - offsetMs(new Date(utcMidnight), zone);
  instant = utcMidnight - offsetMs(new Date(instant), zone);
  return new Date(instant);
}

/** A calendar date `days` later (or earlier). */
export function addDays(iso: string, days: number): string {
  const [y, m, d] = toParts(iso);
  const t = new Date(Date.UTC(y, m - 1, d + days));
  return fromParts(t.getUTCFullYear(), t.getUTCMonth() + 1, t.getUTCDate());
}

/** The first day of the month `monthsBack` months before the month of `iso` (0 = its own). */
export function firstOfMonth(iso: string, monthsBack = 0): string {
  const [y, m] = toParts(iso);
  const t = new Date(Date.UTC(y, m - 1 - monthsBack, 1));
  return fromParts(t.getUTCFullYear(), t.getUTCMonth() + 1, 1);
}

/** The first day of the year of `iso`. */
export function firstOfYear(iso: string): string {
  return `${iso.slice(0, 4)}-01-01`;
}

/** Whole calendar days from `first` to `afterLast`. */
export function daysBetween(first: string, afterLast: string): number {
  const [y1, m1, d1] = toParts(first);
  const [y2, m2, d2] = toParts(afterLast);
  return Math.round((Date.UTC(y2, m2 - 1, d2) - Date.UTC(y1, m1 - 1, d1)) / 86_400_000);
}

/** True for a `yyyy-MM-dd` date (a DateOnly from the API), not an instant. */
export function isCalendarDate(value: unknown): value is string {
  return typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value);
}

/** The browser's own zone — only what a new registration proposes as the business's zone. */
export function browserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}

/** The zone's offset from UTC right now, in minutes (for sorting the pickers). */
export function offsetMinutes(zone: string, now: Date = new Date()): number {
  try { return Math.round(offsetMs(now, zone) / 60_000); } catch { return 0; }
}
