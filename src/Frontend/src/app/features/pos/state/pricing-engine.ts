import { MONEY_SCALE, PRICE_SCALE } from '../../../core/config/app-constants';

/**
 * Prices a sale exactly as the API does — a mirror of PricingEngine.cs and MoneyMath.Allocate
 * (PMS.Domain/Pricing, PMS.Domain/Common). Change one, change both: tests/shared/pricing-vectors.json
 * runs against both (PricingEngineVectorTests.cs, e2e/pricing-engine.unit.spec.ts).
 *
 * Everything is done in whole numbers (BigInt) — cents for money, ten-thousandths for prices and typed
 * values — so the till shows to the cent what the server will charge. Prices are tax-exclusive; tax is
 * charged on what the discounts leave.
 */

export type DiscountKindCode = 'percent' | 'amount';
export type PromotionTypeCode = 'percentage' | 'fixed' | 'buyXGetY';
export type PromotionScopeCode = 'all' | 'categories' | 'products';

export interface ManualDiscount { kind: DiscountKindCode; value: number; reason?: string | null }

export interface PricingLine {
  productId: string;
  categoryId: string;
  quantity: number;
  unitPrice: number;
  discount?: ManualDiscount | null;
}

export interface PricingPromotion {
  id: string;
  name: string;
  type: PromotionTypeCode;
  value: number;
  buyQuantity: number;
  getQuantity: number;
  scope: PromotionScopeCode;
  categoryIds: string[];
  productIds: string[];
}

/** A line-level discount: a promotion's share of the line, or the cashier's own. */
export interface LineDiscountEntry {
  source: 'promotion' | 'line';
  amount: number;
  promotionId?: string;
  name?: string;
  kind?: DiscountKindCode;
  value?: number;
  reason?: string | null;
}

export interface OrderDiscountEntry { kind: DiscountKindCode; value: number; amount: number; reason?: string | null }

export interface PricedSale {
  gross: number[];
  lineEntries: LineDiscountEntry[][];
  orderDiscount: OrderDiscountEntry | null;
  orderShares: number[];
}

export type PricingErrorCode = 'DISCOUNT.EXCEEDS_PRICE' | 'DISCOUNT.FREE_ITEM' | 'DISCOUNT.FREE_SALE';

/**
 * A discount the sale can't take, as the server's `DomainException`: more than the price
 * (`DISCOUNT.EXCEEDS_PRICE`), a typed line discount making the item free (`DISCOUNT.FREE_ITEM`) or
 * discounts bringing the whole sale to zero (`DISCOUNT.FREE_SALE`). `max` is the price it was taken off.
 */
export class PricingError extends Error {
  constructor(readonly code: PricingErrorCode, readonly max: number) { super(`${code} (${max})`); }
}

const PRICE_FACTOR = 10n ** BigInt(PRICE_SCALE);          // price units per currency unit
const MONEY_FACTOR = 10n ** BigInt(MONEY_SCALE);          // cents per currency unit
const PRICE_PER_CENT = PRICE_FACTOR / MONEY_FACTOR;       // price units per cent
const HUNDRED = 100n;

/** n / d, halves away from zero (d > 0). */
function divRound(n: bigint, d: bigint): bigint {
  const q = (2n * (n < 0n ? -n : n) + d) / (2n * d);
  return n < 0n ? -q : q;
}

/** A price or typed value as whole price units (4 decimals), rounded half away from zero. */
function priceUnits(value: number): bigint {
  const scaled = Math.abs(value) * Number(PRICE_FACTOR);
  const units = BigInt(Math.round(scaled + 1e-7));
  return value < 0 ? -units : units;
}

const toMoney = (cents: bigint) => Number(cents) / Number(MONEY_FACTOR);
const minBig = (a: bigint, b: bigint) => (a < b ? a : b);

/** Line gross in cents: unit price × quantity, rounded once. */
function grossCents(line: PricingLine): bigint {
  return divRound(priceUnits(line.unitPrice) * BigInt(line.quantity), PRICE_PER_CENT);
}

function covers(p: PricingPromotion, line: PricingLine): boolean {
  switch (p.scope) {
    case 'all': return true;
    case 'categories': return p.categoryIds.includes(line.categoryId);
    case 'products': return p.productIds.includes(line.productId);
    default: return false;
  }
}

/** A typed discount on `ofCents`, in cents. Throws {@link PricingError} when it is more than that. */
function manualAmount(d: ManualDiscount, ofCents: bigint): bigint {
  const v = priceUnits(d.value);
  const amount = d.kind === 'percent'
    ? divRound(ofCents * v, HUNDRED * PRICE_FACTOR)
    : divRound(v, PRICE_PER_CENT);
  if (amount < 0n || amount > ofCents) throw new PricingError('DISCOUNT.EXCEEDS_PRICE', toMoney(ofCents));
  return amount;
}

/**
 * Splits `cents` across weights (whole price units) in proportion: rounded down to the cent, then the
 * cents left go to the largest remainders (ties: earliest index). Zero weights get nothing.
 */
function allocate(cents: bigint, weights: bigint[]): bigint[] {
  const units = weights.map(w => (w > 0n ? w : 0n));
  const total = units.reduce((s, u) => s + u, 0n);
  const shares = units.map(() => 0n);
  if (cents <= 0n || total <= 0n) return shares;
  const remainders = units.map((u, i) => {
    const product = cents * u;
    shares[i] = product / total;
    return product % total;
  });
  let left = cents - shares.reduce((s, q) => s + q, 0n);
  const order = units.map((_, i) => i).filter(i => units[i] > 0n)
    .sort((a, b) => (remainders[b] > remainders[a] ? 1 : remainders[b] < remainders[a] ? -1 : a - b));
  for (const i of order) {
    if (left <= 0n) break;
    shares[i] += 1n;
    left -= 1n;
  }
  return shares;
}

/** Splits an amount (money) across money weights — the server's `MoneyMath.Allocate`. */
export function allocateMoney(amount: number, weights: number[]): number[] {
  const cents = divRound(priceUnits(amount), PRICE_PER_CENT);
  return allocate(cents, weights.map(priceUnits)).map(toMoney);
}

interface Candidate { promotion: PricingPromotion; saving: bigint; lines: number[]; shares: bigint[] }

function buyXGetY(p: PricingPromotion, lines: PricingLine[], covered: number[]): Candidate | null {
  if (p.buyQuantity <= 0 || p.getQuantity <= 0) return null;
  const groupSize = p.buyQuantity + p.getQuantity;
  const units: { line: number; price: bigint }[] = [];
  for (const i of covered) {
    const price = priceUnits(lines[i].unitPrice);
    for (let q = 0; q < lines[i].quantity; q++) units.push({ line: i, price });
  }
  units.sort((a, b) => (b.price > a.price ? 1 : b.price < a.price ? -1 : a.line - b.line));
  const grouped = Math.floor(units.length / groupSize) * groupSize;
  if (grouped === 0) return null;

  let free = 0n;
  const value = new Map<number, bigint>();
  for (let u = 0; u < grouped; u++) {
    const { line, price } = units[u];
    value.set(line, (value.get(line) ?? 0n) + price);
    if (u % groupSize >= p.buyQuantity) free += price;
  }
  const saving = divRound(free, PRICE_PER_CENT);
  if (saving <= 0n) return null;
  const participating = [...value.keys()].sort((a, b) => a - b);
  return { promotion: p, saving, lines: participating, shares: allocate(saving, participating.map(i => value.get(i)!)) };
}

/**
 * Prices the sale. Promotions must be the running ones, in id order (as `GET /api/promotions/pos` lists
 * them) — ties go to the first. Throws {@link PricingError} when a discount is refused (see its codes).
 */
export function priceSale(lines: PricingLine[], orderDiscount: ManualDiscount | null | undefined, promotions: PricingPromotion[]): PricedSale {
  const gross = lines.map(grossCents);
  const entries: { entry: LineDiscountEntry; cents: bigint }[][] = lines.map(() => []);
  const taken = lines.map(() => false);

  lines.forEach((line, i) => {
    if (!line.discount) return;
    const cents = manualAmount(line.discount, gross[i]);
    if (cents > 0n && cents === gross[i]) throw new PricingError('DISCOUNT.FREE_ITEM', toMoney(gross[i]));
    entries[i].push({
      cents,
      entry: { source: 'line', amount: toMoney(cents), kind: line.discount.kind, value: line.discount.value, reason: clean(line.discount.reason) },
    });
    taken[i] = true;
  });

  for (;;) {
    let best: Candidate | null = null;
    for (const p of promotions) {
      const covered = lines.map((_, i) => i).filter(i => !taken[i] && covers(p, lines[i]));
      if (!covered.length) continue;
      if (p.type === 'buyXGetY') {
        const block = buyXGetY(p, lines, covered);
        if (block && (!best || block.saving > best.saving)) best = block;
        continue;
      }
      const v = priceUnits(p.value);
      for (const i of covered) {
        // A fixed amount that would make the item free does not apply to it.
        if (p.type === 'fixed' && v >= priceUnits(lines[i].unitPrice)) continue;
        let saving = p.type === 'percentage'
          ? divRound(gross[i] * v, HUNDRED * PRICE_FACTOR)
          : divRound(v * BigInt(lines[i].quantity), PRICE_PER_CENT);
        saving = minBig(saving, gross[i]);
        if (saving > 0n && (!best || saving > best.saving)) best = { promotion: p, saving, lines: [i], shares: [saving] };
      }
    }
    if (!best) break;
    best.lines.forEach((i, k) => {
      taken[i] = true;
      if (best!.shares[k] > 0n)
        entries[i].push({ cents: best!.shares[k], entry: { source: 'promotion', amount: toMoney(best!.shares[k]), promotionId: best!.promotion.id, name: best!.promotion.name } });
    });
  }

  const remaining = gross.map((g, i) => g - entries[i].reduce((s, e) => s + e.cents, 0n));
  let order: OrderDiscountEntry | null = null;
  let shares = lines.map(() => 0n);
  if (orderDiscount) {
    const cents = manualAmount(orderDiscount, remaining.reduce((s, r) => s + r, 0n));
    order = { kind: orderDiscount.kind, value: orderDiscount.value, amount: toMoney(cents), reason: clean(orderDiscount.reason) };
    shares = allocate(cents, remaining.map(r => r * PRICE_PER_CENT));
  }
  // Only a buy-X-get-Y promotion may make an item free, and never the whole sale.
  const grossTotal = gross.reduce((s, g) => s + g, 0n);
  const left = remaining.reduce((s, r) => s + r, 0n) - shares.reduce((s, x) => s + x, 0n);
  if (grossTotal > 0n && left <= 0n) throw new PricingError('DISCOUNT.FREE_SALE', toMoney(grossTotal));
  return { gross: gross.map(toMoney), lineEntries: entries.map(e => e.map(x => x.entry)), orderDiscount: order, orderShares: shares.map(toMoney) };
}

/** Everything taken off line `index`: its own discounts plus its share of the order discount. */
export function lineDiscount(priced: PricedSale, index: number): number {
  const cents = priced.lineEntries[index].reduce((s, e) => s + divRound(priceUnits(e.amount), PRICE_PER_CENT), 0n)
    + divRound(priceUnits(priced.orderShares[index]), PRICE_PER_CENT);
  return toMoney(cents);
}

/** A promotion runs at `at` when switched on (the POS list only has those), started, and not ended (end exclusive). */
export function runsAt(p: { startsAt: string; endsAt?: string | null }, at: Date): boolean {
  return new Date(p.startsAt) <= at && (!p.endsAt || at < new Date(p.endsAt));
}

function clean(text: string | null | undefined): string | null {
  const t = text?.trim();
  return t ? t : null;
}
