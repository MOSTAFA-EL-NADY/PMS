/**
 * Up to two initials from a display name, in any script ("Jane Doe" → "JD", "أحمد محمد" → "أم").
 * `Array.from` splits by code point, so letters outside the BMP aren't cut in half.
 */
export function initialsOf(name: string | null | undefined, fallback = '?'): string {
  return (name ?? '').trim().split(/\s+/).filter(Boolean).slice(0, 2)
    .map(part => Array.from(part)[0]).join('').toLocaleUpperCase() || fallback;
}
