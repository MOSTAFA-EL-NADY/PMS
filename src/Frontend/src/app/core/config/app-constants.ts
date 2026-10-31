/**
 * Every tunable number in the frontend, in one place. Change a value here, never at the call site.
 * Values marked "mirrors" must stay equal to the backend constant they name.
 */

/** Rows per page requested from each list endpoint. */
export const PAGE_SIZES = {
  /** API maximum — mirrors `Paging.MaxPageSize`. Used by `ApiService.getAll()`. */
  max: 200,
  products: 200,
  inventory: 200,
  transferHistory: 100,
  posGrid: 60,
  salesHistory: 25,
  returns: 25,
} as const;

/** Input `maxlength`s — mirror `PMS.Domain.Common.FieldLengths`. */
export const FIELD_LENGTHS = {
  paymentReference: 100,
  taxRateName: 100,
  voidReason: 200,
  returnNote: 500,
} as const;

/** Money rounding — mirrors `DecimalPrecision.MoneyScale` (see `pos/state/sale-math.ts`). */
export const MONEY_SCALE = 2;

/** Delays and durations, in milliseconds. */
export const UI_TIMINGS = {
  /** Wait after the last keystroke before searching the POS grid. */
  posSearchDebounceMs: 250,
  /** Wait after a filter change before reloading a list. */
  listReloadDebounceMs: 200,
  /** How long a POS line stays highlighted after an item lands on it. */
  addedHighlightMs: 600,
  /** How long a POS notice (scan miss, stock cap) stays under the scan bar. */
  noticeMs: 4000,
  /** Fallback removal of the receipt print iframe when the browser never fires afterprint. */
  printFrameCleanupMs: 60_000,
} as const;

/** Offline POS (sales queued on the device, synced on reconnect). */
export const OFFLINE_POS = {
  /** Sales sent per sync call — mirrors `SaleLimits.MaxSyncBatchSize`. */
  syncBatchSize: 100,
  /** While offline, or with sales waiting, how often to try the server again. */
  retryMs: 15_000,
  /** Hex characters of the device id printed as an offline sale's provisional reference. */
  referenceLength: 8,
} as const;

/** POS quick-cash buttons round the amount due up to these steps (e.g. 10 / 50 / 100). */
export const POS_QUICK_CASH_STEPS = [10, 50, 100] as const;

/** Most quick-cash buttons the payment dialog shows. */
export const POS_QUICK_CASH_MAX_BUTTONS = 3;

/** Sales history periods, in days back from the start of today (today = 1). */
export const SALES_PERIOD_DAYS = { today: 1, week: 7, month: 30 } as const;

/** Products list: total stock below this shows the "low" badge. */
export const PRODUCT_LOW_STOCK_THRESHOLD = 10;

/** Longest SKU prefix the variant generator derives from a product name. */
export const SKU_PREFIX_MAX_LENGTH = 12;
