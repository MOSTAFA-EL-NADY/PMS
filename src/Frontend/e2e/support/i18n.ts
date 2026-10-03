import { readFileSync } from 'node:fs';
import { join } from 'node:path';

export type Lang = 'en' | 'ar';
export const LANGS: readonly Lang[] = ['en', 'ar'];

type Dict = { [key: string]: string | Dict };

const dictionaries: Record<Lang, Dict> = {
  en: JSON.parse(readFileSync(join(__dirname, '..', '..', 'public', 'i18n', 'en.json'), 'utf8')),
  ar: JSON.parse(readFileSync(join(__dirname, '..', '..', 'public', 'i18n', 'ar.json'), 'utf8')),
};

/** Same lookup + `{{ param }}` interpolation as Transloco, so tests assert on the real copy. */
export function tr(lang: Lang, key: string, params: Record<string, string | number> = {}): string {
  const value = key.split('.').reduce<string | Dict | undefined>(
    (node, part) => (node && typeof node === 'object' ? node[part] : undefined),
    dictionaries[lang],
  );
  if (typeof value !== 'string') throw new Error(`No "${lang}" translation for "${key}"`);
  return value.replace(/{{\s*(\w+)\s*}}/g, (_, name) => String(params[name] ?? `{{ ${name} }}`));
}

/** Top-level namespaces; text matching `<namespace>.<key>` on screen is an untranslated key. */
export const KEY_NAMESPACES = Object.keys(dictionaries.en);
