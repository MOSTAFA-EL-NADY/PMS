import { Injectable, inject } from '@angular/core';
import { ApiRequestError } from '../../../core/api/api.service';
import { PosApi } from '../../../core/api/pos.api';
import { AuthService } from '../../../core/auth/auth.service';
import { PAGE_SIZES } from '../../../core/config/app-constants';
import { Store } from '../../../core/models/inventory.models';
import { PosItem, TaxRate, estimateStockStatus } from '../../../core/models/pos.models';
import { COST_VIEW_PERMISSION } from '../../../core/auth/screen-permissions';
import { PosPromotion } from '../../../core/models/pricing.models';
import { OFFLINE_STORES, offlineDb } from '../../../core/offline/offline-db';
import { OfflineSalesService } from '../../../core/offline/offline-sales.service';

/** What the till needs besides items: kept from the last time the POS was online. */
export interface PosOfflineMeta {
  stores: Store[];
  categories: string[];
  taxRate: TaxRate | null;
  /** Whether the tenant runs the points program (Settings → Loyalty). */
  loyaltyEnabled: boolean;
  /** Promotions the till may apply (absent in snapshots saved before promotions existed). */
  promotions?: PosPromotion[];
  /** The tenant's manual discount limit, in percent (absent in older snapshots: the default applies). */
  maxManualDiscountPercent?: number;
  /** The business's payment switches (absent in older snapshots: every method is offered). */
  cardEnabled?: boolean;
  walletEnabled?: boolean;
}

interface ItemsSnapshot { key: string; items: PosItem[]; savedAt: string }
interface MetaSnapshot extends PosOfflineMeta { key: string }

const ITEM_NOT_FOUND = 'POS.ITEM_NOT_FOUND';

/**
 * The device's saved copy never holds cost: the till may be shared, and a cashier must not find it
 * there. Offline, a till therefore shows no below-cost warning.
 */
function withoutCost(items: PosItem[]): PosItem[] {
  return items.map(i => (i.cost == null ? i : { ...i, cost: null }));
}

/**
 * The till's offline copy of the catalog: every sellable item with its stock per store,
 * downloaded while online. Offline, search and scan run against it, and stock is an ESTIMATE —
 * the snapshot minus what queued offline sales took. The server stays the authority: synced
 * sales may still take stock below zero, which it reports as shortfalls.
 */
@Injectable({ providedIn: 'root' })
export class PosOfflineCatalog {
  private posApi = inject(PosApi);
  private auth = inject(AuthService);
  private offlineSales = inject(OfflineSalesService);

  /** Snapshots already read, by store id. */
  private items = new Map<string, PosItem[]>();

  /** Downloads the store's items. A failure keeps the previous snapshot. */
  refresh(storeId: string): void {
    this.posApi.allItems(storeId).subscribe({
      next: items => {
        this.items.set(storeId, items);
        const snapshot: ItemsSnapshot = { key: this.key(`items:${storeId}`), items: withoutCost(items), savedAt: new Date().toISOString() };
        offlineDb.put(OFFLINE_STORES.snapshots, snapshot).catch(() => undefined);
      },
      error: () => undefined,
    });
  }

  async meta(): Promise<PosOfflineMeta | null> {
    try {
      return (await offlineDb.get<MetaSnapshot>(OFFLINE_STORES.snapshots, this.key('meta'))) ?? null;
    } catch {
      return null;
    }
  }

  async saveMeta(patch: Partial<PosOfflineMeta>): Promise<void> {
    const current = await this.meta();
    const meta: MetaSnapshot = { stores: [], categories: [], taxRate: null, loyaltyEnabled: false, ...current, ...patch, key: this.key('meta') };
    await offlineDb.put(OFFLINE_STORES.snapshots, meta).catch(() => undefined);
  }

  /**
   * Same matching as the API's grid search: name, SKU or barcode contains the text; optional category;
   * only items with stock left. Stock here is the estimate (snapshot minus queued offline sales), so an
   * item the till sold out of while offline leaves the grid.
   */
  async search(storeId: string, query?: string, category?: string): Promise<PosItem[]> {
    const text = query?.trim().toLocaleLowerCase();
    return (await this.load(storeId))
      .filter(i => !category || i.category === category)
      .filter(i => !text || [i.name, i.sku, i.barcode ?? ''].some(v => v.toLocaleLowerCase().includes(text)))
      .map(i => this.estimate(storeId, i))
      .filter(i => i.onHand > 0)
      .sort((a, b) => a.name.localeCompare(b.name) || a.sku.localeCompare(b.sku))
      .slice(0, PAGE_SIZES.posGrid);
  }

  /** Same rule as `GET /api/pos/items/scan`: exact barcode, else case-insensitive SKU; barcode wins. */
  async scan(storeId: string, code: string): Promise<PosItem> {
    const items = await this.load(storeId);
    const sku = code.toLocaleLowerCase();
    const item = items.find(i => i.barcode === code) ?? items.find(i => i.sku.toLocaleLowerCase() === sku);
    if (!item) throw new ApiRequestError([{ code: ITEM_NOT_FOUND, devMessage: `No offline item matches '${code}'.`, params: { code } }], 404);
    return this.estimate(storeId, item);
  }

  /** An online sale took stock: mirror it so the snapshot stays close until the next refresh. */
  recordSale(storeId: string, lines: { variantId: string; quantity: number }[]): void {
    const items = this.items.get(storeId);
    if (!items) return;
    const sold = new Map(lines.map(l => [l.variantId, l.quantity]));
    const updated = items.map(i => {
      if (!sold.has(i.variantId)) return i;
      const onHand = i.onHand - sold.get(i.variantId)!;
      return { ...i, onHand, stockStatus: estimateStockStatus(onHand, i.reorderPoint, i.stockStatus) };
    });
    this.items.set(storeId, updated);
    const snapshot: ItemsSnapshot = { key: this.key(`items:${storeId}`), items: withoutCost(updated), savedAt: new Date().toISOString() };
    offlineDb.put(OFFLINE_STORES.snapshots, snapshot).catch(() => undefined);
  }

  private async load(storeId: string): Promise<PosItem[]> {
    let items = this.items.get(storeId);
    if (!items) {
      const snapshot = await offlineDb.get<ItemsSnapshot>(OFFLINE_STORES.snapshots, this.key(`items:${storeId}`)).catch(() => undefined);
      items = snapshot?.items ?? [];
      this.items.set(storeId, items);
    }
    return items;
  }

  /** Snapshot stock minus what queued offline sales took (they aren't on the server yet). */
  private estimate(storeId: string, item: PosItem): PosItem {
    // The in-memory copy outlives a sign-out on this device, so another user's cost never reaches a cashier.
    if (item.cost != null && !this.auth.can(COST_VIEW_PERMISSION)) item = { ...item, cost: null };
    const onHand = item.onHand - this.offlineSales.heldQuantity(storeId, item.variantId);
    if (onHand === item.onHand) return item;
    return { ...item, onHand, stockStatus: estimateStockStatus(onHand, item.reorderPoint, item.stockStatus) };
  }

  private key(what: string): string {
    return `${this.auth.user()?.tenantId ?? ''}:${what}`;
  }
}
