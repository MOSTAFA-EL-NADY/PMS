/**
 * Keyboard support for a `role="tablist"` (WAI-ARIA tabs pattern, automatic activation):
 * ArrowRight/ArrowLeft move to the next/previous tab — mirrored in RTL, where the next tab sits to
 * the left — wrapping at the ends, Home/End jump to the first/last tab.
 *
 * Returns the index of the tab to select, or null when the key is not a tab key (let it through).
 * The caller selects that tab and moves focus to it (`focusTab`).
 */
export function tabKeyTarget(event: KeyboardEvent, current: number, count: number): number | null {
  if (count <= 0) return null;
  const rtl = (event.currentTarget as HTMLElement | null)?.closest('[dir]')?.getAttribute('dir') === 'rtl';
  const forward = rtl ? 'ArrowLeft' : 'ArrowRight';
  const backward = rtl ? 'ArrowRight' : 'ArrowLeft';
  switch (event.key) {
    case forward: return (current + 1) % count;
    case backward: return (current - 1 + count) % count;
    case 'Home': return 0;
    case 'End': return count - 1;
    default: return null;
  }
}

/** Moves focus to the tab with this id (a tab with tabindex -1 can still take focus from script). */
export function focusTab(id: string): void {
  document.getElementById(id)?.focus();
}
