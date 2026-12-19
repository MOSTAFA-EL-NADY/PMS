import { round2 } from './sale-math';

/**
 * The most a user held to a manual discount limit may take off `base` by hand: `maxPercent` of it,
 * rounded to the cent. Mirrors the server's `ManualDiscountLimit` (PMS.Domain/Pricing) — a line
 * discount is judged against the line's gross, the sale discount against the sale after line
 * discounts. Change one, change both.
 */
export function discountCap(base: number, maxPercent: number): number {
  return round2(base * maxPercent / 100);
}
