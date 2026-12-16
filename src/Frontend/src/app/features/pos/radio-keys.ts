/**
 * Keyboard support for a button group with role="radiogroup" / role="radio" and a roving tabindex
 * (only the checked radio is a tab stop). Arrow keys move and select, wrapping at the ends; Left and
 * Right are mirrored in right-to-left layouts, Home and End jump to the first and last.
 *
 * Call from the radio's (keydown) with its index; returns the index to select (focus is already
 * moved there), or null when the key isn't one of these.
 */
export function radioKeyStep(event: KeyboardEvent, index: number, count: number): number | null {
  const radio = event.currentTarget as HTMLElement | null;
  if (!radio || count < 1) return null;
  const rtl = getComputedStyle(radio).direction === 'rtl';
  let next: number;
  switch (event.key) {
    case 'ArrowDown': next = index + 1; break;
    case 'ArrowUp': next = index - 1; break;
    case 'ArrowRight': next = rtl ? index - 1 : index + 1; break;
    case 'ArrowLeft': next = rtl ? index + 1 : index - 1; break;
    case 'Home': next = 0; break;
    case 'End': next = count - 1; break;
    default: return null;
  }
  event.preventDefault();
  next = (next + count) % count;
  const radios = radio.closest('[role="radiogroup"]')?.querySelectorAll<HTMLElement>('[role="radio"]');
  radios?.[next]?.focus();
  return next;
}
