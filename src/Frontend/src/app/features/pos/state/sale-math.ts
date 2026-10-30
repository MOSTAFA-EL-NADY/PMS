import { MONEY_SCALE } from '../../../core/config/app-constants';

/**
 * Mirrors the API's SaleMath (PMS.Application/Features/SalesAndPos/Common/SaleMath.cs) so the total
 * shown to the cashier is exactly the amount checkout will accept. Change one, change both.
 */

const MONEY_FACTOR = 10 ** MONEY_SCALE;

/** MONEY_SCALE (2) decimals, halves away from zero. The epsilon absorbs binary noise (e.g. 1.005 * 100). */
export function round2(amount: number): number {
  return Math.sign(amount) * Math.round(Math.abs(amount) * MONEY_FACTOR + 1e-9) / MONEY_FACTOR;
}

/** Tax on a tax-exclusive net amount. */
export function lineTax(net: number, ratePercent: number): number {
  return round2(net * ratePercent / 100);
}
