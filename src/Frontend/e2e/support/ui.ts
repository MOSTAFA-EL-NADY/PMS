import { Locator, Page } from '@playwright/test';

/** Locators shared by the feature specs. */

const escape = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** The input/select of a `.form-group` whose label is `label` (or starts with it). */
export function field(scope: Page | Locator, label: string, { exact = true } = {}): Locator {
  const text = new RegExp(`^\\s*${escape(label)}${exact ? '\\s*$' : ''}`);
  const page = 'page' in scope ? scope.page() : scope;
  return scope.locator('.form-group')
    .filter({ has: page.locator('label.form-label', { hasText: text }) })
    // A search box above a list filters the list; the field is the list (or the input) itself.
    .locator('input:not([type="search"]), select').first();
}

export const modal = (page: Page) => page.locator('.modal-panel');
export const rows = (page: Page) => page.locator('.data-table tbody tr');
export const cell = (row: Locator, index: number) => row.locator('td').nth(index);
