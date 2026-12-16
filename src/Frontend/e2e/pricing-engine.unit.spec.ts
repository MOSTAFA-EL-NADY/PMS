import { expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import {
  ManualDiscount, PricingError, PricingLine, PricingPromotion, allocateMoney, lineDiscount, priceSale, runsAt,
} from '../src/app/features/pos/state/pricing-engine';

/**
 * The POS pricing engine against tests/shared/pricing-vectors.json — the same cases the server's
 * PricingEngine runs (PricingEngineVectorTests.cs), so the till and the API agree to the cent.
 * Plain TypeScript in Node (no browser).
 */

interface VectorLine { product: string; category: string; quantity: number; unitPrice: number; discount?: ManualDiscount }
interface VectorPromotion extends Partial<PricingPromotion> { id: string; categories?: string[]; products?: string[] }
interface VectorCase {
  name: string;
  lines: VectorLine[];
  orderDiscount?: ManualDiscount;
  promotions: VectorPromotion[];
  expectError?: string;
  expect?: { lines: { entries: { source: string; promotion?: string; amount: number }[]; orderShare: number }[]; orderAmount: number | null };
}

const vectors = JSON.parse(readFileSync(join(__dirname, '..', '..', '..', 'tests', 'shared', 'pricing-vectors.json'), 'utf8')) as
  { ids: Record<string, string>; cases: VectorCase[] };
const id = (alias: string) => vectors.ids[alias];

for (const c of vectors.cases) {
  test(`pricing vector: ${c.name}`, () => {
    const lines: PricingLine[] = c.lines.map(l => ({
      productId: id(l.product), categoryId: id(l.category), quantity: l.quantity, unitPrice: l.unitPrice, discount: l.discount,
    }));
    const promotions: PricingPromotion[] = c.promotions.map(p => ({
      id: id(p.id), name: p.name!, type: p.type!, value: p.value ?? 0, buyQuantity: p.buyQuantity ?? 0, getQuantity: p.getQuantity ?? 0,
      scope: p.scope!, categoryIds: (p.categories ?? []).map(id), productIds: (p.products ?? []).map(id),
    }));

    if (c.expectError) {
      expect(() => priceSale(lines, c.orderDiscount, promotions)).toThrow(PricingError);
      try { priceSale(lines, c.orderDiscount, promotions); } catch (e) { expect((e as PricingError).code).toBe(c.expectError); }
      return;
    }

    const priced = priceSale(lines, c.orderDiscount, promotions);
    c.expect!.lines.forEach((want, i) => {
      expect(priced.lineEntries[i].map(e => ({ source: e.source, promotion: e.promotionId, amount: e.amount })))
        .toEqual(want.entries.map(e => ({ source: e.source, promotion: e.promotion ? id(e.promotion) : undefined, amount: e.amount })));
      expect(priced.orderShares[i]).toBe(want.orderShare);
    });
    expect(priced.orderDiscount?.amount ?? null).toBe(c.expect!.orderAmount);
  });
}

test('allocation matches the server (largest remainder, earliest index on ties)', () => {
  expect(allocateMoney(10, [10, 20, 3.33])).toEqual([3, 6, 1]);
  expect(allocateMoney(0.01, [1, 1, 1])).toEqual([0.01, 0, 0]);
  expect(allocateMoney(100, [1, 1, 1])).toEqual([33.34, 33.33, 33.33]);
  expect(allocateMoney(5, [0, 0])).toEqual([0, 0]);
});

test('a line discount adds its own entries and its share of the order discount', () => {
  const line = (unitPrice: number, discount?: ManualDiscount): PricingLine => ({ productId: 'p', categoryId: 'c', quantity: 1, unitPrice, discount });
  const priced = priceSale([line(100, { kind: 'percent', value: 10 }), line(50)], { kind: 'percent', value: 20 }, []);
  expect([lineDiscount(priced, 0), lineDiscount(priced, 1)]).toEqual([28, 10]);
});

test('a promotion runs from its start up to (not including) its end', () => {
  const at = new Date('2026-12-01T12:00:00Z');
  expect(runsAt({ startsAt: '2026-12-01T12:00:00Z', endsAt: null }, at)).toBe(true);
  expect(runsAt({ startsAt: '2026-11-01T00:00:00Z', endsAt: '2026-12-01T12:00:00Z' }, at)).toBe(false);
  expect(runsAt({ startsAt: '2026-12-02T00:00:00Z' }, at)).toBe(false);
});
