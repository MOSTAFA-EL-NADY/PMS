import { expect, test } from '@playwright/test';
import {
  addDays, dateIn, daysBetween, firstOfMonth, firstOfYear, isCalendarDate, offsetMinutes, startOfDayIn, todayIn, wallClockIn,
} from '../src/app/core/time/zoned-date';
import { dayCount, lastDay, lastDays, periodDays, toReportRange } from '../src/app/features/reports/report-period';
import { excelValue } from '../src/app/features/reports/export/excel-export';

/**
 * Calendar days in a business time zone — plain TypeScript, run by the Playwright runner in Node
 * (no browser). The app counts a branch's days in the branch's zone (the business's main zone for
 * all branches) wherever the computer running the browser is, so these never read the Node
 * process's own zone.
 */

const at = (iso: string) => new Date(iso);

test('a day starts at midnight in the zone, whatever the computer\'s zone', () => {
  expect(startOfDayIn('2026-03-02', 'Africa/Cairo').toISOString()).toBe('2026-03-01T22:00:00.000Z');
  expect(startOfDayIn('2026-03-02', 'Asia/Tokyo').toISOString()).toBe('2026-03-01T15:00:00.000Z');
  expect(startOfDayIn('2026-03-02', 'UTC').toISOString()).toBe('2026-03-02T00:00:00.000Z');
  expect(startOfDayIn('2026-03-02', 'America/New_York').toISOString()).toBe('2026-03-02T05:00:00.000Z');
  // Kiritimati is UTC+14: its day starts the afternoon before in UTC.
  expect(startOfDayIn('2026-03-02', 'Pacific/Kiritimati').toISOString()).toBe('2026-03-01T10:00:00.000Z');
});

test('daylight saving: the midnight after a change uses the new offset', () => {
  // New York moves to UTC−4 on 8 March 2026 at 02:00.
  expect(startOfDayIn('2026-03-08', 'America/New_York').toISOString()).toBe('2026-03-08T05:00:00.000Z');
  expect(startOfDayIn('2026-03-09', 'America/New_York').toISOString()).toBe('2026-03-09T04:00:00.000Z');
  // Cairo keeps summer time (UTC+3) from the last Friday of April 2026.
  expect(startOfDayIn('2026-05-01', 'Africa/Cairo').toISOString()).toBe('2026-04-30T21:00:00.000Z');
});

test('the date of an instant, and today, follow the zone', () => {
  const lateUtc = at('2026-03-01T23:30:00Z');
  expect(dateIn(lateUtc, 'UTC')).toBe('2026-03-01');
  expect(dateIn(lateUtc, 'Africa/Cairo')).toBe('2026-03-02');
  expect(dateIn(lateUtc, 'America/Los_Angeles')).toBe('2026-03-01');
  expect(todayIn('Asia/Tokyo', at('2026-12-31T16:00:00Z'))).toBe('2027-01-01');
  expect(wallClockIn(lateUtc, 'Africa/Cairo')).toEqual({ year: 2026, month: 3, day: 2, hour: 1, minute: 30 });
  expect(offsetMinutes('Asia/Kolkata', at('2026-01-01T00:00:00Z'))).toBe(330);
});

test('calendar arithmetic stays on dates', () => {
  expect(addDays('2026-02-28', 1)).toBe('2026-03-01');
  expect(addDays('2028-02-28', 1)).toBe('2028-02-29');
  expect(addDays('2026-01-01', -1)).toBe('2025-12-31');
  expect(firstOfMonth('2026-03-17')).toBe('2026-03-01');
  expect(firstOfMonth('2026-01-17', 1)).toBe('2025-12-01');
  expect(firstOfYear('2026-03-17')).toBe('2026-01-01');
  expect(daysBetween('2026-03-01', '2026-04-01')).toBe(31);
  expect(isCalendarDate('2026-03-01')).toBe(true);
  expect(isCalendarDate('2026-03-01T00:00:00Z')).toBe(false);
});

test('report periods are days ending today in the report\'s zone', () => {
  expect(lastDays(7, '2026-03-10')).toEqual({ first: '2026-03-04', afterLast: '2026-03-11' });
  expect(periodDays('today', '2026-03-10')).toEqual({ first: '2026-03-10', afterLast: '2026-03-11' });
  expect(periodDays('thisMonth', '2026-03-10')).toEqual({ first: '2026-03-01', afterLast: '2026-03-11' });
  expect(periodDays('custom', '2026-03-10', { from: '2026-02-01', to: '2026-02-28' })).toEqual({ first: '2026-02-01', afterLast: '2026-03-01' });
  expect(periodDays('custom', '2026-03-10', { from: '2026-03-05', to: '2026-03-01' })).toBeNull();
  expect(periodDays('custom', '2026-03-10', { from: '', to: '2026-03-01' })).toBeNull();
  const week = periodDays('week', '2026-03-10')!;
  expect(dayCount(week)).toBe(7);
  expect(lastDay(week)).toBe('2026-03-10');
});

test('a range goes to the API as the zone\'s two midnights', () => {
  const days = { first: '2026-03-01', afterLast: '2026-03-04' };
  expect(toReportRange(days, 'Africa/Cairo', 'store-1')).toEqual({
    from: '2026-02-28T22:00:00.000Z', to: '2026-03-03T22:00:00.000Z', storeId: 'store-1',
  });
  expect(toReportRange(days, 'UTC')).toEqual({ from: '2026-03-01T00:00:00.000Z', to: '2026-03-04T00:00:00.000Z', storeId: undefined });
});

test('exported times are the wall clock of the export\'s zone', () => {
  expect(excelValue('2026-03-01T23:30:00Z', 'dateTime', 'Africa/Cairo')).toEqual(new Date(Date.UTC(2026, 2, 2, 1, 30)));
  expect(excelValue('2026-03-01T23:30:00Z', 'dateTime', 'Asia/Tokyo')).toEqual(new Date(Date.UTC(2026, 2, 2, 8, 30)));
  // A calendar date is that date in every zone.
  expect(excelValue('2026-03-01', 'date', 'Asia/Tokyo')).toEqual(new Date(Date.UTC(2026, 2, 1)));
});
