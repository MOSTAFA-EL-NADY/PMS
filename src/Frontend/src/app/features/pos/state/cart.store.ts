import { computed } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { PosItem } from '../../../core/models/pos.models';
import { isBelowCost } from '../../../shared/utils/below-cost';
import { lineTax, round2 } from './sale-math';
import { LineDiscountEntry, ManualDiscount, PricedSale, PricingError, lineDiscount, priceSale, runsAt } from './pricing-engine';
import { PosPromotion } from '../../../core/models/pricing.models';
import { uuidv7 } from '../../../shared/utils/uuid';
import { CustomerTierCode } from '../../../core/models/customer.models';

export interface CartLine {
  variantId: string;
  productId: string;
  categoryId: string;
  name: string;
  sku: string;
  unitPrice: number;
  quantity: number;
  /** Stock at the selected store when the item was added/refreshed — the client-side cap. */
  onHand: number;
  attributeValues: Record<string, string>;
  /** The cashier's discount on this line; it replaces any promotion. */
  discount?: ManualDiscount | null;
  /** Unit cost, only when the server sent it (owner, manager); never for a cashier. */
  cost?: number | null;
}

/** A cart line as priced: its gross, its discounts (own + share of the order discount) and the promotion/manual entries. */
export interface PricedCartLine {
  gross: number;
  discount: number;
  net: number;
  entries: LineDiscountEntry[];
}

/** The customer the sale is rung up for (earns the points). */
export interface CartCustomer {
  id: string;
  name: string;
  phone?: string | null;
  loyaltyPoints: number;
  tier: CustomerTierCode;
}

/** Paying with points, when the tenant allows it: what a point is worth and the fewest per sale. */
export interface PointsRedemption {
  pointValue: number;
  minPoints: number;
}

/** The part of the cart "Clear sale" empties, kept so the clear can be undone. */
export interface CartSnapshot {
  lines: CartLine[];
  customer: CartCustomer | null;
  orderDiscount: ManualDiscount | null;
}

interface CartState {
  /** Store the till sells from (store context). Remembered on this device. */
  storeId: string | null;
  lines: CartLine[];
  /** Tenant default tax rate (0 = untaxed). Prices are tax-exclusive. */
  taxRatePercent: number;
  /**
   * Client-generated id for the sale being rung up. Kept across retries so a resent checkout
   * (network blip, 409) can never sell twice; replaced once the sale completes.
   */
  orderId: string;
  customer: CartCustomer | null;
  /** The tenant runs the points program: with it off the POS shows no points or tiers. */
  loyaltyEnabled: boolean;
  /** Points can pay for sales (null: they can't). */
  redemption: PointsRedemption | null;
  /** The cashier's discount on the whole sale. */
  orderDiscount: ManualDiscount | null;
  /** Promotions the till may apply (switched on, not over), in id order. */
  promotions: PosPromotion[];
  /** The moment promotions are checked against; refreshed when they load and when payment opens. */
  pricedAt: number;
}

const STORE_KEY = 'pms_pos_store';

function readStoreId(): string | null {
  try { return localStorage.getItem(STORE_KEY); } catch { return null; }
}

function rememberStoreId(storeId: string): void {
  try { localStorage.setItem(STORE_KEY, storeId); } catch { /* storage unavailable */ }
}

/**
 * POS cart + store context (NgRx SignalStore, per CLAUDE.md). Root-provided so the cart survives
 * navigating away from the POS and back. Totals are a preview — the server prices the sale.
 */
export const CartStore = signalStore(
  { providedIn: 'root' },
  withState<CartState>({
    storeId: readStoreId(),
    lines: [],
    taxRatePercent: 0,
    orderId: uuidv7(),
    customer: null,
    loyaltyEnabled: false,
    redemption: null,
    orderDiscount: null,
    promotions: [],
    pricedAt: Date.now(),
  }),
  withComputed(({ lines, taxRatePercent, orderDiscount, promotions, pricedAt }) => {
    const running = computed(() => {
      const at = new Date(pricedAt());
      return promotions().filter(p => runsAt(p, at));
    });
    // The same engine as the server (pricing-engine.ts), so the total shown is the total charged.
    // A typed discount that no longer fits (the quantity went down) is reported, and the sale is
    // shown without the cashier's discounts until it's fixed.
    const pricing = computed<{ priced: PricedSale; error: PricingError | null }>(() => {
      const pricingLines = lines().map(l => ({
        productId: l.productId, categoryId: l.categoryId, quantity: l.quantity, unitPrice: l.unitPrice, discount: l.discount,
      }));
      try {
        return { priced: priceSale(pricingLines, orderDiscount(), running()), error: null };
      } catch (e) {
        if (!(e instanceof PricingError)) throw e;
        return { priced: priceSale(pricingLines.map(l => ({ ...l, discount: null })), null, running()), error: e };
      }
    });
    const priced = computed<PricedCartLine[]>(() => {
      const p = pricing().priced;
      return p.gross.map((gross, i) => {
        const discount = lineDiscount(p, i);
        return { gross, discount, net: round2(gross - discount), entries: p.lineEntries[i] };
      });
    });
    const subtotal = computed(() => round2(priced().reduce((sum, l) => sum + l.gross, 0)));
    const discount = computed(() => round2(priced().reduce((sum, l) => sum + l.discount, 0)));
    const tax = computed(() => round2(priced().reduce((sum, l) => sum + lineTax(l.net, taxRatePercent()), 0)));
    return {
      itemCount: computed(() => lines().reduce((sum, l) => sum + l.quantity, 0)),
      isEmpty: computed(() => lines().length === 0),
      runningPromotions: running,
      priced,
      /**
       * Per line: what it sells for, after every discount on it, is below what its units cost. Only
       * lines that carry a cost can be judged, so a cashier's till never shows this.
       */
      belowCost: computed(() => priced().map((p, i) => {
        const line = lines()[i];
        return line?.cost != null && isBelowCost(p.net, round2(line.cost * line.quantity));
      })),
      /** What the order discount came to (null without one). */
      orderDiscountAmount: computed(() => pricing().priced.orderDiscount?.amount ?? null),
      /** Set while a typed discount is more than what it's taken off. */
      pricingError: computed(() => pricing().error),
      subtotal,
      discount,
      tax,
      total: computed(() => round2(subtotal() - discount() + tax())),
    };
  }),
  withMethods(store => {
    function addUnits(item: PosItem, wanted: number): number {
      const existing = store.lines().find(l => l.variantId === item.variantId);
      const have = existing?.quantity ?? 0;
      const added = Math.max(0, Math.min(wanted, item.onHand - have));
      if (!added) return 0;
      const line: CartLine = {
        variantId: item.variantId,
        productId: item.productId,
        categoryId: item.categoryId,
        name: item.name,
        sku: item.sku,
        unitPrice: item.price,
        quantity: have + added,
        onHand: item.onHand,
        attributeValues: item.attributeValues,
        discount: existing?.discount ?? null,
        cost: item.cost ?? null,
      };
      patchState(store, {
        lines: existing
          ? store.lines().map(l => (l.variantId === item.variantId ? line : l))
          : [...store.lines(), line],
      });
      return added;
    }

    return {
      selectStore(storeId: string): void {
        if (storeId === store.storeId()) return;
        rememberStoreId(storeId);
        // Stock and availability are per store: a cart built for another store doesn't carry over.
        patchState(store, { storeId, lines: [], orderDiscount: null });
      },

      setLoyaltyEnabled(loyaltyEnabled: boolean): void {
        patchState(store, { loyaltyEnabled });
      },

      setRedemption(redemption: PointsRedemption | null): void {
        patchState(store, { redemption });
      },

      setCustomer(customer: CartCustomer | null): void {
        patchState(store, { customer });
      },

      setTaxRate(ratePercent: number): void {
        patchState(store, { taxRatePercent: ratePercent });
      },

      setPromotions(promotions: PosPromotion[]): void {
        patchState(store, { promotions, pricedAt: Date.now() });
      },

      /** Re-checks which promotions are running now (one may have started or ended since they loaded). */
      reprice(): void {
        patchState(store, { pricedAt: Date.now() });
      },

      setLineDiscount(variantId: string, discount: ManualDiscount | null): void {
        patchState(store, { lines: store.lines().map(l => (l.variantId === variantId ? { ...l, discount } : l)) });
      },

      setOrderDiscount(orderDiscount: ManualDiscount | null): void {
        patchState(store, { orderDiscount });
      },

      /** Adds one unit. Returns false when stock at the store doesn't allow another. */
      add(item: PosItem): boolean {
        return addUnits(item, 1) > 0;
      },

      /**
       * Adds up to `quantity` units in one go (a `12*code` scan) — the same cap as adding them one by one:
       * as many as the stock at the store allows. Returns how many were added (0: none fit).
       */
      addMany(item: PosItem, quantity: number): number {
        return addUnits(item, quantity);
      },

      /** Changes a line's quantity by delta; removes it at 0. Returns false when stock is exceeded. */
      changeQuantity(variantId: string, delta: number): boolean {
        const line = store.lines().find(l => l.variantId === variantId);
        if (!line) return false;
        const quantity = line.quantity + delta;
        if (quantity > line.onHand) return false;
        patchState(store, {
          lines: quantity <= 0
            ? store.lines().filter(l => l.variantId !== variantId)
            : store.lines().map(l => (l.variantId === variantId ? { ...l, quantity } : l)),
        });
        return true;
      },

      remove(variantId: string): void {
        patchState(store, { lines: store.lines().filter(l => l.variantId !== variantId) });
      },

      /** Void: empties the cart (customer too) but keeps the pending order id (nothing was sold). */
      clear(): void {
        patchState(store, { lines: [], customer: null, orderDiscount: null });
      },

      /**
       * Sets a line's quantity to what the cashier typed, kept between 1 and the stock on hand.
       * Returns the quantity the line now has (null: no such line).
       */
      setQuantity(variantId: string, quantity: number): number | null {
        const line = store.lines().find(l => l.variantId === variantId);
        if (!line) return null;
        const clamped = Math.max(1, Math.min(Math.trunc(quantity), line.onHand));
        if (clamped !== line.quantity) {
          patchState(store, { lines: store.lines().map(l => (l.variantId === variantId ? { ...l, quantity: clamped } : l)) });
        }
        return clamped;
      },

      /** What "Clear sale" takes away — kept by the POS so the clear can be undone. */
      snapshot(): CartSnapshot {
        return { lines: store.lines(), customer: store.customer(), orderDiscount: store.orderDiscount() };
      },

      /** Puts a cleared sale back exactly as it was (lines, quantities, discounts, customer). */
      restore(snapshot: CartSnapshot): void {
        patchState(store, { lines: snapshot.lines, customer: snapshot.customer, orderDiscount: snapshot.orderDiscount });
      },

      /** After a successful sale: empty cart, no customer and a fresh id for the next one. */
      completeSale(): void {
        patchState(store, { lines: [], customer: null, orderDiscount: null, orderId: uuidv7() });
      },
    };
  }),
);
