import { Injectable, inject } from '@angular/core';
import { Subscription } from 'rxjs';
import { ApiRequestError } from '../../../core/api/api.service';
import { PosApi } from '../../../core/api/pos.api';
import { AuthService } from '../../../core/auth/auth.service';
import { OFFLINE_POS, PAGE_SIZES } from '../../../core/config/app-constants';
import { ConnectivityService } from '../../../core/offline/connectivity.service';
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

/**
 * The saved copy of one store's items. `asOf` is the server's time the copy was read (what the next
 * refresh asks for changes since) and `fullAt` the server's time of the last whole download; both
 * are absent in copies saved before refreshes existed, which are then downloaded whole once.
 */
interface ItemsSnapshot { key: string; items: PosItem[]; savedAt: string; asOf?: string; fullAt?: string }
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

  private connectivity = inject(ConnectivityService);

  /** Snapshots already read, by store id. */
  private items = new Map<string, PosItem[]>();
  /** The download running now (one at a time), and the store it is for. */
  private download: { storeId: string; sub: Subscription } | null = null;
  /** The store the till sells at, refreshed every hour while the app is open. */
  private keptStoreId: string | null = null;
  private timer: ReturnType<typeof setInterval> | null = null;

  /**
   * Keeps the till's copy for `storeId` up to date: brings it up to date now (opening the till),
   * then every `snapshotRefreshMinutes` while the app is open. In the background, one request at a
   * time, so scans and checkout never wait behind it.
   */
  keepFresh(storeId: string): void {
    this.keptStoreId = storeId;
    this.refresh(storeId);
    this.timer ??= setInterval(() => {
      if (this.keptStoreId && this.connectivity.online() && this.auth.user()) this.refresh(this.keptStoreId);
    }, OFFLINE_POS.snapshotRefreshMinutes * 60_000);
  }

  /**
   * Brings the store's copy up to date. A copy that has a server time is updated in place with only
   * what changed since then (usually a few rows); a missing one, or one whose last whole download is
   * older than `snapshotFullReloadHours`, is downloaded whole. Another store's download is stopped.
   * `force` restarts a download already running for this store (offline sales just reached the
   * server, so what it would bring may be out of date). A failure keeps the previous copy.
   */
  refresh(storeId: string, options: { force?: boolean } = {}): void {
    if (this.download?.storeId === storeId && !options.force) return; // already on it
    this.download?.sub.unsubscribe();
    this.download = null;
    const ticket = { storeId, sub: new Subscription() };
    this.download = ticket;
    void this.saved(storeId).then(saved => {
      if (this.download !== ticket) return; // replaced while reading the saved copy
      const now = Date.now();
      const whole = !saved?.asOf || !saved.fullAt
        || now - Date.parse(saved.fullAt) >= OFFLINE_POS.snapshotFullReloadHours * 3_600_000;
      const changes = whole ? undefined : saved!.asOf;
      const upserts = new Map<string, PosItem>();
      const removed = new Set<string>();
      let asOf: string | undefined;
      ticket.sub.add(this.posApi.snapshotPages(storeId, changes).subscribe({
        next: page => {
          asOf ??= page.asOf;
          for (const item of page.items) upserts.set(item.variantId, item);
          for (const id of page.removedIds) removed.add(id);
        },
        complete: () => {
          if (this.download === ticket) this.download = null;
          const base = whole ? [] : (this.items.get(storeId) ?? saved?.items ?? []);
          const merged = base.filter(i => !removed.has(i.variantId) && !upserts.has(i.variantId)).concat([...upserts.values()]);
          this.items.set(storeId, merged);
          const snapshot: ItemsSnapshot = {
            key: this.key(`items:${storeId}`), items: withoutCost(merged), savedAt: new Date().toISOString(),
            asOf, fullAt: whole ? asOf : saved?.fullAt,
          };
          offlineDb.put(OFFLINE_STORES.snapshots, snapshot).catch(() => undefined);
        },
        error: () => { if (this.download === ticket) this.download = null; },
      }));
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
    // The sale doesn't make the copy any fresher: keep its times, so the hourly refresh still runs.
    void this.saved(storeId).then(saved => {
      const snapshot: ItemsSnapshot = {
        key: this.key(`items:${storeId}`), items: withoutCost(updated),
        savedAt: saved?.savedAt ?? new Date().toISOString(), asOf: saved?.asOf, fullAt: saved?.fullAt,
      };
      offlineDb.put(OFFLINE_STORES.snapshots, snapshot).catch(() => undefined);
    });
  }

  private async load(storeId: string): Promise<PosItem[]> {
    let items = this.items.get(storeId);
    if (!items) {
      items = (await this.saved(storeId))?.items ?? [];
      this.items.set(storeId, items);
    }
    return items;
  }

  /** The copy saved on the device for the store, if any. */
  private saved(storeId: string): Promise<ItemsSnapshot | undefined> {
    return offlineDb.get<ItemsSnapshot>(OFFLINE_STORES.snapshots, this.key(`items:${storeId}`)).catch(() => undefined);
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
