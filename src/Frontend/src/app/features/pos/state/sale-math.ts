/**
 * Mirrors the API's SaleMath (PMS.Application/Features/SalesAndPos/Common/SaleMath.cs) so the total
 * shown to the cashier is exactly the amount checkout will accept. Change one, change both.
 */

/** 2 decimals, halves away from zero. The epsilon absorbs binary noise (e.g. 1.005 * 100). */
export function round2(amount: number): number {
  return Math.sign(amount) * Math.round(Math.abs(amount) * 100 + 1e-9) / 100;
}

/** Tax on a tax-exclusive net amount. */
export function lineTax(net: number, ratePercent: number): number {
  return round2(net * ratePercent / 100);
}
