import { Injectable, inject } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';
import { OFFLINE_POS } from '../../../core/config/app-constants';
import { OFFLINE_STORES, offlineDb } from '../../../core/offline/offline-db';
import { CartCustomer } from '../state/cart.store';

interface RecentSnapshot { key: string; customers: CartCustomer[] }

/**
 * Customers recently rung up on this device, newest first, kept in the offline snapshots store so
 * the POS picker still finds them with the server unreachable. Only customers the cashier picked
 * are kept — the device never holds the whole customer list.
 */
@Injectable({ providedIn: 'root' })
export class PosRecentCustomers {
  private auth = inject(AuthService);

  async list(): Promise<CartCustomer[]> {
    const snapshot = await offlineDb.get<RecentSnapshot>(OFFLINE_STORES.snapshots, this.key()).catch(() => undefined);
    return snapshot?.customers ?? [];
  }

  async remember(customer: CartCustomer): Promise<void> {
    const customers = [customer, ...(await this.list()).filter(c => c.id !== customer.id)].slice(0, OFFLINE_POS.recentCustomers);
    await offlineDb.put<RecentSnapshot>(OFFLINE_STORES.snapshots, { key: this.key(), customers }).catch(() => undefined);
  }

  /** Offline search over the recent customers, by name or phone digits. */
  async search(term: string): Promise<CartCustomer[]> {
    const all = await this.list();
    const text = term.trim().toLocaleLowerCase();
    if (!text) return all;
    const digits = toDigits(text);
    return all.filter(c => c.name.toLocaleLowerCase().includes(text)
      || (!!digits && toDigits(c.phone ?? '').includes(digits)));
  }

  private key(): string {
    return `${this.auth.user()?.tenantId ?? ''}:recentCustomers`;
  }
}

const DECIMAL_DIGIT = /^\p{Nd}$/u;

/** Digits only, any script's digits as Western ones — like the server's `Customer.NormalizePhone`. */
export function toDigits(value: string): string {
  let out = '';
  for (const ch of value) {
    if (!DECIMAL_DIGIT.test(ch)) continue;
    // Unicode decimal digits come in runs of ten, zero first: walk back to the run's start.
    const code = ch.codePointAt(0)!;
    let zero = code;
    while (DECIMAL_DIGIT.test(String.fromCodePoint(zero - 1))) zero--;
    out += String((code - zero) % 10);
  }
  return out;
}
