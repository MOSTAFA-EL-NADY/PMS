import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiError, ApiRequestError } from '../api/api.service';
import { PosApi, TaxRateApi } from '../api/pos.api';
import { AuthService } from '../auth/auth.service';
import { OFFLINE_POS } from '../config/app-constants';
import { CheckoutPaymentRequest, OfflineSaleRequest, OfflineSaleResult } from '../models/pos.models';
import { ManualDiscountRequest, OfflineLineDiscountRequest } from '../models/pricing.models';
import { ConnectivityService } from './connectivity.service';
import { OFFLINE_STORES, offlineDb } from './offline-db';

/** Server rejections that are worth resending as they are (another till held the stock row). */
const RETRYABLE_CODES = new Set(['COMMON.CONCURRENCY_CONFLICT']);

export interface OfflineSaleLine {
  variantId: string;
  name: string;
  sku: string;
  quantity: number;
  unitPrice: number;
  taxRatePercent: number;
  /** The line's promotion or manual discount as charged (absent on sales queued before discounts). */
  discounts?: OfflineLineDiscountRequest[];
  /** The line's share of the order discount, for the receipt (the server re-splits it the same way). */
  orderShare?: number;
}

/**
 * A sale rung up offline, as stored on the device. `pending` until the server records it (then it
 * is deleted); `rejected` sales stay — they're never lost — until someone resends them.
 */
export interface OfflineSale {
  id: string;
  tenantId: string;
  storeId: string;
  store: string;
  /** The branch's address when the sale was rung up, for its receipt (absent on older queued sales). */
  storeAddress?: string | null;
  cashierUserId: string;
  cashier: string;
  /** Device clock, UTC ISO. */
  transactionDateTime: string;
  taxRateId?: string | null;
  /** The sale's customer, if any — and their name, for the receipt. */
  customerId?: string | null;
  customer?: string | null;
  lines: OfflineSaleLine[];
  /** The cashier's discount on the whole sale, and what it came to. */
  orderDiscount?: ManualDiscountRequest | null;
  orderDiscountAmount?: number;
  payments: CheckoutPaymentRequest[];
  /** Paid in part, the rest owed by the customer (always with `customerId`). */
  payLater?: boolean;
  state: 'pending' | 'rejected';
  /** Why the server rejected it — a code, translated at display time. */
  error?: ApiError | null;
}

/** A sale this session synced: its real receipt number and any stock it took below zero. */
export interface SyncedOfflineSale {
  id: string;
  number: string;
  stockShortfalls: string[];
  /** `CUSTOMER.NOT_FOUND` when the server kept the sale without its customer. */
  customerWarning?: string | null;
}

/**
 * The offline sales queue: sales are written to IndexedDB first, then sent to `POST /api/pos/sync`
 * — oldest first, in batches — whenever the API is reachable (on reconnect, on a timer, or on
 * demand). Lives for the whole signed-in session so sales sync from any screen.
 */
@Injectable({ providedIn: 'root' })
export class OfflineSalesService {
  private posApi = inject(PosApi);
  private taxRateApi = inject(TaxRateApi);
  private auth = inject(AuthService);
  private connectivity = inject(ConnectivityService);

  private all = signal<OfflineSale[]>([]);
  private loaded = false;

  /** This tenant's queued sales, oldest first. */
  readonly sales = computed(() => {
    const tenantId = this.auth.user()?.tenantId;
    return this.all().filter(s => s.tenantId === tenantId)
      .sort((a, b) => a.transactionDateTime.localeCompare(b.transactionDateTime));
  });
  readonly pending = computed(() => this.sales().filter(s => s.state === 'pending'));
  readonly rejected = computed(() => this.sales().filter(s => s.state === 'rejected'));
  readonly syncing = signal(false);
  /** Sales synced during this session, newest first. */
  readonly synced = signal<SyncedOfflineSale[]>([]);
  /** Bumped after every sync that recorded something — stock on the server has changed. */
  readonly syncCount = signal(0);

  constructor() {
    // Reconnected (or signed in): send what's waiting.
    effect(() => {
      if (this.connectivity.online() && this.auth.user()) untracked(() => void this.syncNow());
    });
    setInterval(() => this.tick(), OFFLINE_POS.retryMs);
  }

  /** Reads the queue from the device. Safe to call more than once. */
  async load(): Promise<void> {
    if (this.loaded) return;
    try {
      this.all.set(await offlineDb.getAll<OfflineSale>(OFFLINE_STORES.sales));
      this.loaded = true;
      void this.syncNow();
    } catch {
      // No IndexedDB here: offline selling is unavailable, online selling is unaffected.
    }
  }

  /** Saves a sale on the device. Rejects if it couldn't be stored — the sale must not be lost silently. */
  async enqueue(sale: OfflineSale): Promise<void> {
    await offlineDb.put(OFFLINE_STORES.sales, sale);
    this.all.update(list => [...list.filter(s => s.id !== sale.id), sale]);
    void this.syncNow();
  }

  /** Sends a rejected sale again (after the cause was fixed, e.g. a deleted item restored). */
  async retry(id: string): Promise<void> {
    const sale = this.all().find(s => s.id === id);
    if (!sale) return;
    await this.save({ ...sale, state: 'pending', error: null });
    await this.syncNow();
  }

  /** Sends every pending sale, oldest first. Stops at the first network failure. */
  async syncNow(): Promise<void> {
    if (this.syncing() || !this.connectivity.online() || !this.auth.user()) return;
    const queue = this.pending();
    if (!queue.length) return;

    this.syncing.set(true);
    try {
      for (let i = 0; i < queue.length; i += OFFLINE_POS.syncBatchSize) {
        if (!(await this.send(queue.slice(i, i + OFFLINE_POS.syncBatchSize)))) break;
      }
    } finally {
      this.syncing.set(false);
    }
  }

  /** Quantity of a variant held by pending sales at a store — taken off the offline stock estimate. */
  heldQuantity(storeId: string, variantId: string): number {
    return this.sales()
      .filter(s => s.storeId === storeId)
      .reduce((sum, s) => sum + s.lines.filter(l => l.variantId === variantId).reduce((n, l) => n + l.quantity, 0), 0);
  }

  /** The short reference printed on an offline sale until it has a receipt number. */
  static reference(id: string): string {
    return id.replace(/-/g, '').slice(-OFFLINE_POS.referenceLength).toUpperCase();
  }

  /** Returns false when the server couldn't be reached (stop and try later). */
  private async send(batch: OfflineSale[]): Promise<boolean> {
    try {
      const results = await firstValueFrom(this.posApi.sync(batch.map(toRequest)));
      await this.apply(results);
      return true;
    } catch (e) {
      if (!(e instanceof ApiRequestError) || e.status !== 400) return false;
      // The whole batch was refused because one sale is malformed: send them one by one so only
      // that sale is held back.
      if (batch.length > 1) {
        for (const sale of batch) if (!(await this.send([sale]))) return false;
        return true;
      }
      await this.save({ ...batch[0], state: 'rejected', error: e.errors[0] ?? null });
      return true;
    }
  }

  private async apply(results: OfflineSaleResult[]): Promise<void> {
    const synced: SyncedOfflineSale[] = [];
    for (const result of results) {
      const sale = this.all().find(s => s.id === result.id);
      if (!sale) continue;
      if (result.status === 'rejected') {
        if (!RETRYABLE_CODES.has(result.error?.code ?? '')) await this.save({ ...sale, state: 'rejected', error: result.error ?? null });
        continue;
      }
      await offlineDb.delete(OFFLINE_STORES.sales, sale.id);
      this.all.update(list => list.filter(s => s.id !== sale.id));
      synced.push({
        id: sale.id, number: result.number ?? '', stockShortfalls: result.stockShortfalls ?? [],
        customerWarning: result.customerWarning ?? null,
      });
    }
    if (synced.length) {
      this.synced.update(list => [...synced.reverse(), ...list]);
      this.syncCount.update(n => n + 1);
    }
  }

  private async save(sale: OfflineSale): Promise<void> {
    await offlineDb.put(OFFLINE_STORES.sales, sale);
    this.all.update(list => list.map(s => (s.id === sale.id ? sale : s)));
  }

  /** While the network is up but the API isn't answering, ask it now and then; any answer flips us back online. */
  private tick(): void {
    if (!this.auth.user()) return;
    if (this.connectivity.online()) void this.syncNow();
    else if (this.connectivity.networkUp()) this.taxRateApi.getDefault().subscribe({ error: () => undefined });
  }
}

function toRequest(sale: OfflineSale): OfflineSaleRequest {
  return {
    id: sale.id,
    storeId: sale.storeId,
    cashierUserId: sale.cashierUserId,
    customerId: sale.customerId ?? undefined,
    transactionDateTime: sale.transactionDateTime,
    lines: sale.lines.map(l => ({
      variantId: l.variantId, quantity: l.quantity, unitPrice: l.unitPrice,
      taxRatePercent: l.taxRatePercent, taxRateId: sale.taxRateId, discounts: l.discounts ?? [],
    })),
    orderDiscount: sale.orderDiscount ?? null,
    payments: sale.payments,
    payLater: sale.payLater ?? false,
  };
}
