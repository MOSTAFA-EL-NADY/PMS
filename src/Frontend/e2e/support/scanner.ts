import { Page } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { KEY_NAMESPACES, Lang } from './i18n';

/**
 * Finds UI text that isn't in the active language. Project DATA (names, SKUs, categories…)
 * may be in any language and is allow-listed; everything else must be translated.
 */

/** Mock data strings from StaticDataService — only the fields that hold data, never UI codes. */
function mockDataStrings(): string[] {
  const src = readFileSync(join(__dirname, '..', '..', 'src', 'app', 'core', 'services', 'static-data.service.ts'), 'utf8');
  const out = new Set<string>();
  const dataField = /\b(name|customer|supplier|contact|category|store|productName|email|phone|sku|barcode|id|orderId|initials|label)\s*:\s*'([^']+)'/g;
  for (const m of src.matchAll(dataField)) out.add(m[2]);
  for (const m of src.matchAll(/attributeValues:\s*\{([^}]*)\}/g)) {
    for (const v of m[1].matchAll(/'([^']+)'/g)) out.add(v[1]);
  }
  for (const m of src.matchAll(/\['([^']+)',\s*\d+\]/g)) out.add(m[1]); // salesByCategory tuples
  out.add('Downtown Store'); // settings.storeName mock value
  return [...out];
}

const MOCK_DATA = mockDataStrings();

/** Technical tokens that read the same in every language. */
const TECHNICAL: RegExp[] = [
  /[\w.+-]+@[\w-]+(\.[\w-]+)+/g,                 // emails
  /\bhttps?:\/\/\S+/g,                            // urls
  /#?\b[A-Z]{2,}(-[\w؀-ۿ]+)+/g,         // ids / SKUs: #POS-0421, PO-2024001, TSH-CLS-001
  /#\d+\b/g,                                      // receipt numbers: #1, #42 (sequential per store)
  /\b[A-Z][a-z]+(?:\/[A-Za-z0-9_+-]+)+/g,         // IANA time zones: America/New_York, America/Argentina/Buenos_Aires, Etc/GMT+3
  /\b[A-Z]{3}\b/g,                                // ISO currency codes: USD, EGP
  /\b(SKU|PMS|SMS|F4|JPG|PNG|WebP|GIF|MB|Excel|CSV|Microsoft 365|English|Enter)\b/g,
  /\bUS\$/g,                                      // CLDR's USD symbol in Arabic ("\b" can't follow "$")
  /\bX\b|\bY\b/g,                                 // "Buy X Get Y" promo type in Arabic copy
];

export interface Finding { where: string; text: string }

export interface ScanOptions {
  /** Extra data strings created by the test (tenant, user, product names…). */
  data?: string[];
}

export async function findUntranslated(page: Page, lang: Lang, options: ScanOptions = {}): Promise<Finding[]> {
  const raw = await page.evaluate(() => {
    const items: { where: string; text: string }[] = [];
    // checkVisibility also covers hidden ancestors (e.g. the print-only, English receipt).
    const visible = (el: Element) => el.checkVisibility({ visibilityProperty: true });
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) {
      const node = walker.currentNode as Text;
      const parent = node.parentElement;
      if (!parent || parent.closest('script,style,svg,noscript') || !visible(parent)) continue;
      const text = node.textContent?.trim();
      if (text) items.push({ where: 'text', text });
    }
    for (const attr of ['placeholder', 'title', 'aria-label']) {
      document.querySelectorAll(`[${attr}]`).forEach(el => {
        const text = el.getAttribute(attr)?.trim();
        if (text) items.push({ where: attr, text });
      });
    }
    return items;
  });

  const data = [...MOCK_DATA, ...(options.data ?? [])].sort((a, b) => b.length - a.length);
  const keyPattern = new RegExp(`\\b(${KEY_NAMESPACES.join('|')})\\.[A-Za-z][\\w.-]*`);
  const findings: Finding[] = [];

  for (const item of raw) {
    if (keyPattern.test(item.text)) {
      findings.push({ where: `${item.where} (raw key)`, text: item.text });
      continue;
    }
    // Lone initials ("JA", "أم") are derived from user names — data, in whatever script.
    if (/^\p{L}{1,2}$/u.test(item.text) && item.text === item.text.toLocaleUpperCase()) continue;

    let residue = item.text;
    for (const value of data) residue = residue.replace(wholeWord(value), ' ');
    for (const pattern of TECHNICAL) residue = residue.replace(pattern, ' ');

    const wrongScript = lang === 'ar'
      ? /[A-Za-z]{2,}/.test(residue)
      // The language switcher always offers "العربية" by name; anything else Arabic is a leak.
      : /[؀-ۿ]/.test(residue.replace('العربية', ''));
    if (wrongScript) findings.push(item);
  }
  return dedupe(findings);
}

/** Data strips only as a whole token: size "S" must not eat the S out of "SKU". */
const wordCache = new Map<string, RegExp>();
function wholeWord(value: string): RegExp {
  let re = wordCache.get(value);
  if (!re) {
    const escaped = value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    re = new RegExp(`(?<![\\p{L}\\p{N}])${escaped}(?![\\p{L}\\p{N}])`, 'gu');
    wordCache.set(value, re);
  }
  return re;
}

function dedupe(findings: Finding[]): Finding[] {
  const seen = new Set<string>();
  return findings.filter(f => (seen.has(f.where + f.text) ? false : (seen.add(f.where + f.text), true)));
}

/** Collects Transloco "missing translation" warnings and page errors for the whole test. */
export function watchConsole(page: Page): string[] {
  const problems: string[] = [];
  page.on('console', msg => {
    const text = msg.text();
    if (/missing translation|\[i18n\]/i.test(text)) problems.push(`console: ${text}`);
  });
  page.on('pageerror', err => problems.push(`pageerror: ${err.message}`));
  return problems;
}
