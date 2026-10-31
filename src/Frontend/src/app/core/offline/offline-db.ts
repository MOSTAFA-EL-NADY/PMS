/**
 * The device's own database (IndexedDB) for the offline POS. Two stores:
 * - `sales`: sales rung up offline, kept until the server has recorded them (key: order id);
 * - `snapshots`: what the till needs to keep selling offline — items with stock per store, plus
 *   stores, categories and the tax rate (key: `<tenantId>:<what>`).
 *
 * Every call rejects when IndexedDB is unavailable (e.g. some private windows); callers decide
 * whether that blocks them (saving a sale) or not (refreshing a snapshot).
 */

const DB_NAME = 'pms-offline';
const DB_VERSION = 1;

export const OFFLINE_STORES = { sales: 'sales', snapshots: 'snapshots' } as const;
export type OfflineStoreName = typeof OFFLINE_STORES[keyof typeof OFFLINE_STORES];

let opening: Promise<IDBDatabase> | null = null;

function open(): Promise<IDBDatabase> {
  opening ??= new Promise<IDBDatabase>((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, DB_VERSION);
    request.onupgradeneeded = () => {
      const db = request.result;
      if (!db.objectStoreNames.contains(OFFLINE_STORES.sales)) db.createObjectStore(OFFLINE_STORES.sales, { keyPath: 'id' });
      if (!db.objectStoreNames.contains(OFFLINE_STORES.snapshots)) db.createObjectStore(OFFLINE_STORES.snapshots, { keyPath: 'key' });
    };
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  }).catch(error => {
    opening = null; // let a later call try again
    throw error;
  });
  return opening;
}

/** Runs one request in its own transaction; resolves once the transaction has committed. */
async function run<T>(store: OfflineStoreName, mode: IDBTransactionMode, op: (s: IDBObjectStore) => IDBRequest<T>): Promise<T> {
  const db = await open();
  return new Promise<T>((resolve, reject) => {
    const tx = db.transaction(store, mode);
    const request = op(tx.objectStore(store));
    tx.oncomplete = () => resolve(request.result);
    tx.onerror = () => reject(tx.error);
    tx.onabort = () => reject(tx.error);
  });
}

export const offlineDb = {
  get: <T>(store: OfflineStoreName, key: string) => run<T | undefined>(store, 'readonly', s => s.get(key)),
  getAll: <T>(store: OfflineStoreName) => run<T[]>(store, 'readonly', s => s.getAll()),
  put: <T>(store: OfflineStoreName, value: T) => run(store, 'readwrite', s => s.put(value)).then(() => undefined),
  delete: (store: OfflineStoreName, key: string) => run(store, 'readwrite', s => s.delete(key)).then(() => undefined),
};
