/**
 * When an item sells below what it cost: the price is under a cost that was entered. A cost of 0
 * (none entered yet) is never "below"; a price equal to the cost is at cost. Mirrors the backend's
 * `Domain/Pricing/BelowCost` — change both together. The Products page shows the server's flag; this
 * is only for warnings while something is typed or rung up.
 */
export function isBelowCost(price: number | null | undefined, cost: number | null | undefined): boolean {
  // Nothing typed yet is not a price to judge.
  if (price === null || price === undefined || cost === null || cost === undefined) return false;
  if ((price as unknown) === '' || (cost as unknown) === '') return false;
  const p = Number(price);
  const c = Number(cost);
  return Number.isFinite(p) && Number.isFinite(c) && c > 0 && p < c;
}
