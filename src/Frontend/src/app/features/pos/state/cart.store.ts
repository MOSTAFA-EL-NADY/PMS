import { computed } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { PosItem } from '../../../core/models/pos.models';
import { lineTax, round2 } from './sale-math';
import { uuidv7 } from '../../../shared/utils/uuid';
import { CustomerTierCode } from '../../../core/models/customer.models';

export interface CartLine {
  variantId: string;
  name: string;
  sku: string;
  unitPrice: number;
  quantity: number;
  /** Stock at the selected store when the item was added/refreshed — the client-side cap. */
  onHand: number;
  attributeValues: Record<string, string>;
}

/** The customer the sale is rung up for (earns the points). */
export interface CartCustomer {
  id: string;
  name: string;
  phone?: string | null;
  loyaltyPoints: number;
  tier: CustomerTierCode;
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
  }),
  withComputed(({ lines, taxRatePercent }) => {
    const nets = computed(() => lines().map(l => round2(l.unitPrice * l.quantity)));
    const subtotal = computed(() => round2(nets().reduce((sum, n) => sum + n, 0)));
    const tax = computed(() => round2(nets().reduce((sum, n) => sum + lineTax(n, taxRatePercent()), 0)));
    return {
      itemCount: computed(() => lines().reduce((sum, l) => sum + l.quantity, 0)),
      isEmpty: computed(() => lines().length === 0),
      subtotal,
      tax,
      total: computed(() => round2(subtotal() + tax())),
    };
  }),
  withMethods(store => ({
    selectStore(storeId: string): void {
      if (storeId === store.storeId()) return;
      rememberStoreId(storeId);
      // Stock and availability are per store: a cart built for another store doesn't carry over.
      patchState(store, { storeId, lines: [] });
    },

    setLoyaltyEnabled(loyaltyEnabled: boolean): void {
      patchState(store, { loyaltyEnabled });
    },

    setCustomer(customer: CartCustomer | null): void {
      patchState(store, { customer });
    },

    setTaxRate(ratePercent: number): void {
      patchState(store, { taxRatePercent: ratePercent });
    },

    /** Adds one unit. Returns false when stock at the store doesn't allow another. */
    add(item: PosItem): boolean {
      const existing = store.lines().find(l => l.variantId === item.variantId);
      const quantity = (existing?.quantity ?? 0) + 1;
      if (quantity > item.onHand) return false;
      const line: CartLine = {
        variantId: item.variantId,
        name: item.name,
        sku: item.sku,
        unitPrice: item.price,
        quantity,
        onHand: item.onHand,
        attributeValues: item.attributeValues,
      };
      patchState(store, {
        lines: existing
          ? store.lines().map(l => (l.variantId === item.variantId ? line : l))
          : [...store.lines(), line],
      });
      return true;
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
      patchState(store, { lines: [], customer: null });
    },

    /** After a successful sale: empty cart, no customer and a fresh id for the next one. */
    completeSale(): void {
      patchState(store, { lines: [], customer: null, orderId: uuidv7() });
    },
  })),
);
