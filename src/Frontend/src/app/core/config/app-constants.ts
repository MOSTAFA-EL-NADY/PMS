/**
 * Every tunable number in the frontend, in one place. Change a value here, never at the call site.
 * Values marked "mirrors" must stay equal to the backend constant they name.
 */

/** Rows per page requested from each list endpoint. */
export const PAGE_SIZES = {
  /** API maximum — mirrors `Paging.MaxPageSize`. Used by `ApiService.getAll()`. */
  max: 200,
  /**
   * Rows per page of a bulk (cursor) list — mirrors `Paging.MaxBulkPageSize`. Used by
   * `ApiService.getAllByCursor()` (the till's offline copy, labels).
   */
  bulk: 5000,
  /**
   * Rows per request of the two stock exports, the whole list at once: the server adds all the stock
   * up for every page. Mirrors `Paging.MaxStockExportSize`.
   */
  stockExport: 200_000,
  /** Rows per page of the products table (search, filters and the total run on the server). */
  products: 50,
  /** Rows per page of the inventory table (the totals above it come from the server). */
  inventory: 50,
  transferHistory: 100,
  /** Settings → Backups (desktop edition): backups per page (the newest 14 are kept by default). */
  desktopBackups: 20,
  posGrid: 60,
  salesHistory: 25,
  returns: 25,
  suppliers: 25,
  purchaseOrders: 25,
  /** Rows the purchase order item picker shows for a search. */
  purchasePicker: 20,
  /** Rows the inventory Adjust / Transfer item picker shows for a search (searched on the server). */
  inventoryPicker: 20,
  /** Report tables — mirrors `Paging.ReportPageSize`. */
  reports: 25,
  /** Rows on each dashboard card (top products, recent sales, low stock). */
  dashboardCard: 5,
  expenses: 25,
  customers: 25,
  users: 25,
  /** A customer's points ledger on the detail page. */
  customerLedger: 25,
  /** A customer's purchase history on the detail page. */
  customerOrders: 10,
  /** Settings → Subscription: payments per page. Mirror `Paging.SubscriptionPaymentsPageSize`. */
  subscriptionPayments: 10,
  /** The landing page's plans — mirrors `Paging.PublicPlansPageSize`. */
  publicPlans: 10,
  /** Matches the POS customer picker shows for a search. */
  customerPicker: 10,
  promotions: 24,
  /** Products the promotion form's picker shows for a search. */
  promotionPicker: 20,
} as const;

/** Input `maxlength`s — mirror `PMS.Domain.Common.FieldLengths`. */
export const FIELD_LENGTHS = {
  /** Desktop edition. Mirror `RecoveryKeys.MaxTypedLength`, `DesktopLimits.LicenseFileMaxLength` / `FolderPathMaxLength`. */
  recoveryKey: 64,
  licenseFile: 8000,
  folderPath: 1000,
  /** Mirror `FieldLengths.ReceiptHeaderNote` / `ReceiptFooterMessage` (Settings → Receipts). */
  receiptHeaderNote: 200,
  receiptFooterMessage: 300,
  /** Mirror `FieldLengths.TenantName` (the business's name). */
  tenantName: 200,
  paymentReference: 100,
  taxRateName: 100,
  voidReason: 200,
  returnNote: 500,
  supplierName: 200,
  contactName: 150,
  email: 256,
  phone: 40,
  address: 500,
  supplierNotes: 1000,
  purchaseOrderNotes: 1000,
  /** Mirror `FieldLengths.SupplierInvoiceNumber`. */
  supplierInvoiceNumber: 50,
  receiptNote: 500,
  closeReason: 500,
  paymentNote: 500,
  /** Mirror `FieldLengths.ExpenseCategory` / `ExpenseNote`. */
  expenseCategory: 100,
  expenseNote: 500,
  /** Mirror `FieldLengths.CustomerName` / `CustomerNotes` / `LoyaltyNote`. */
  customerName: 200,
  customerNotes: 1000,
  loyaltyNote: 200,
  /** Mirror `FieldLengths.PromotionName` / `DiscountReason`. */
  promotionName: 200,
  discountReason: 200,
  /** Mirror `FieldLengths.ProductName` / `Sku` / `Barcode`. */
  productName: 200,
  sku: 64,
  barcode: 64,
  /** Mirror `FieldLengths.CategoryName` / `AttributeKey` / `AttributeLabel` / `AttributeValue`. */
  categoryName: 100,
  attributeKey: 50,
  attributeLabel: 100,
  attributeValue: 100,
  /** Mirrors `FieldLengths.StoreName`. */
  storeName: 200,
  /** Mirror `FieldLengths.TransferNotes` / `AuditReason` (stock adjustment reason). */
  transferNotes: 500,
  auditReason: 500,
  /** Mirrors `FieldLengths.Username`. */
  username: 150,
} as const;

/**
 * "No filter" value of list filters (category, status, …). Empty, so it can never collide with a
 * real value such as a category the user named "All"; the label shown is `common.all`.
 */
export const ALL_FILTER = '';

/** Category suggestions on the expense form (labels `expenses.suggested.*`); users may type any other. */
export const EXPENSE_SUGGESTED_CATEGORIES = [
  'rent', 'salaries', 'utilities', 'marketing', 'maintenance', 'delivery', 'bankFees', 'other',
] as const;

/** Purchasing request limits — mirror `PurchaseLimits`. */
/** Category limits — mirror `CategoryLimits`. */
export const CATEGORY_LIMITS = {
  /** Frontend only: up to this many categories the Products page filters with one button each, above it with a list (B12). */
  filterPillsMax: 12,
  maxAttributesOnCreate: 10,   // CategoryLimits.MaxAttributesOnCreate
} as const;

export const PURCHASE_LIMITS = {
  maxLinesPerOrder: 500,
  maxLineQuantity: 100_000,
} as const;

/** Importing a supplier's invoice file (Excel/CSV) into the invoice editor. */
export const INVOICE_IMPORT = {
  /** Most rows a file may have — mirrors `PurchaseLimits.MaxImportRows`. */
  maxRows: 1000,
  /** Largest file accepted, in bytes (2 MB). */
  maxFileBytes: 2 * 1024 * 1024,
  /** Most bytes an .xlsx may unpack to (guards against zip bombs). */
  maxUnzippedBytes: 20 * 1024 * 1024,
  /** File rows shown in the column preview. */
  previewRows: 5,
  /** Most supplier item code characters — mirrors `FieldLengths.SupplierItemCode`. */
  maxCodeLength: 50,
  /** The template's file name (ASCII, so every browser saves it as is). */
  templateFileName: 'invoice-import-template.xlsx',
  /** Column widths of the template, in characters. */
  templateColumnWidth: 18,
  /** Device storage key prefix for the columns last chosen for a supplier. */
  mappingStorageKey: 'pms.importMapping.',
} as const;

/** Loyalty limits — mirror `LoyaltyLimits`. */
export const LOYALTY_LIMITS = {
  maxAdjustmentPoints: 1_000_000,
  maxAmountPerPoint: 1_000_000,
  maxTierThreshold: 100_000_000,
  maxPointValue: 1_000_000,        // LoyaltyLimits.MaxPointValue
  maxMinRedeemPoints: 1_000_000,   // LoyaltyLimits.MaxMinRedeemPoints
  pointValueScale: 4,              // DecimalPrecision.PriceScale
} as const;

/** How far a typed decimal may sit from its rounded value and still count as "no more decimals" (binary floating point). */
export const FLOAT_TOLERANCE = 1e-6;

/** Points the Settings → Loyalty hint prices ("100 points pay …"). */
export const LOYALTY_EXAMPLE_POINTS = 100;

/** Promotion and discount limits — mirror `PromotionLimits` and `ManualDiscountRequestValidator.MaxPercent`. */
export const PRICING_LIMITS = {
  /** The cashier's manual discount limit until the owner sets one — mirrors `PosSettings.DefaultMaxManualDiscountPercent`. */
  defaultMaxManualDiscountPercent: 10,
  maxPercent: 100, // exclusive: a percent discount or promotion is below 100 (mirrors ManualDiscountRequestValidator / PromotionLimits.MaxPercent)
  maxBuyGetQuantity: 100,
  maxTargets: 500,
} as const;

/** Decimals a unit cost keeps — mirrors `DecimalPrecision.PriceScale`. */
export const PRICE_SCALE = 4;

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
/**
 * Pages `ApiService.getAll()` asks for at once. More would queue the user's next request (a scan,
 * a checkout) behind them: a browser opens only a few connections to one server.
 */
export const PAGE_FETCH_CONCURRENCY = 2;

export const OFFLINE_POS = {
  /**
   * How often an open till refreshes its offline copy of the catalog in the background, with only
   * what changed since the last copy (owner's choice, 2026-12-22: every hour). Opening the till also
   * brings it up to date, with the changes only.
   */
  snapshotRefreshMinutes: 60,
  /**
   * After this long the till downloads the whole copy again instead of only the changes, which also
   * clears anything a refresh can't see (a picture deleted outright).
   */
  snapshotFullReloadHours: 24,
  /** Sales sent per sync call — mirrors `SaleLimits.MaxSyncBatchSize`. */
  syncBatchSize: 100,
  /** While offline, or with sales waiting, how often to try the server again. */
  retryMs: 15_000,
  /** Hex characters of the device id printed as an offline sale's provisional reference. */
  referenceLength: 8,
  /** Customers picked at the till kept on the device, so the picker still finds them offline. */
  recentCustomers: 50,
} as const;

/** POS cashier shortcuts. */
export const POS = {
  /** Largest N a `N*code` scan accepts (adds N units of the code in one lookup). */
  maxScanMultiplier: 999,
  /**
   * Largest quantity typed into a cart line. Above it the box puts the line's quantity back: a
   * barcode scanned into the box by mistake (8–13 digits) must not be sold as a quantity.
   */
  maxTypedQuantity: 9999,
  /** How long "Clear sale" can be undone, in milliseconds. */
  undoClearMs: 5000,
  /**
   * A checkout another till's save got in the way of (409) is sent once more after a random wait
   * in this range, so two tills that clashed don't send again at the same instant.
   */
  checkoutRetryDelayMs: { min: 150, max: 600 },
} as const;

/** Sales history periods, in days back from the start of today (today = 1). */
/**
 * Zone of businesses and branches whose zone isn't known yet (sessions cached before zones were
 * stored). Mirrors `TimeZones.Default`.
 */
export const DEFAULT_TIME_ZONE = 'Africa/Cairo';

export const SALES_PERIOD_DAYS = { today: 1, week: 7, month: 30 } as const;

/** Reports and dashboard. */
export const REPORTS = {
  /** A report card's amount longer than this (formatted) is set smaller so it fits its card (B15). */
  longAmountChars: 14,
  /** Longest range a report covers — mirrors `ReportLimits.MaxRangeDays`. */
  maxRangeDays: 367,
  /** Mirrors `ReportLimits.DefaultSlowMoverDays`. */
  defaultSlowMoverDays: 30,
  /** "Not sold in N days" choices on the slow-movers table (each ≤ `ReportLimits.MaxSlowMoverDays`). */
  slowMoverDayChoices: [30, 60, 90, 180] as const,
  /** Days the dashboard trend shows when the period is too short to draw one. */
  dashboardTrendDays: 7,
  /** Most axis labels a trend chart prints; with more days, every n-th day is labelled. */
  maxTrendLabels: 15,
  /** Gridlines a trend chart aims for above its baseline (rounded to "nice" amounts). */
  trendTickCount: 4,
  /** Least space between two day labels under a trend chart, in px. */
  trendLabelGapPx: 12,
  /** Within this many px of a chart edge the tooltip aligns to that edge instead of centring. */
  trendTooltipEdgePx: 80,
} as const;

/** Report exports (Excel / PDF), generated in the browser. */
export const EXPORT = {
  /** Longest worksheet name Excel accepts. */
  sheetNameMax: 31,
  /** Excel column widths, in characters. */
  columnWidth: { label: 30, name: 34, code: 20, number: 16, date: 18 },
  /** Excel number formats; `{c}` is replaced by the tenant's currency code. */
  numberFormat: {
    money: '#,##0.00 "{c}"',
    unitMoney: '#,##0.00## "{c}"',
    count: '#,##0',
    percent: '0.0%',
    date: 'yyyy-mm-dd',
    dateTime: 'yyyy-mm-dd hh:mm',
  },
} as const;

/** Account rules — mirror `AccountRules` (PMS.Application, Identity/Common). */
export const ACCOUNT_RULES = {
  /** Mirrors `AccountRules.MinPasswordLength`. */
  minPasswordLength: 8,
  /** Mirrors `AccountRules.MaxPasswordLength`. */
  maxPasswordLength: 128,
} as const;

/**
 * Currencies offered when a tenant registers (ISO 4217; one currency per tenant, fixed at
 * registration). The API accepts any 3-letter code — `RegisterTenantCommandValidator`:
 * NotEmpty + Length(`FieldLengths.CurrencyCode` = 3) — so this list is the UI's choice, not a
 * backend rule. The first entry is the form's default.
 */
export const REGISTRATION_CURRENCIES = ['EGP', 'SAR', 'AED', 'KWD', 'QAR', 'BHD', 'OMR', 'JOD', 'USD', 'EUR', 'GBP'] as const;
export type RegistrationCurrency = typeof REGISTRATION_CURRENCIES[number];
export const DEFAULT_REGISTRATION_CURRENCY: RegistrationCurrency = REGISTRATION_CURRENCIES[0];

/**
 * Longest SKU prefix derived from a product name (whole words, "-" between them): room for a
 * two-word name such as "بنطلون-ميلتون". Well inside the backend's SKU limit (FieldLengths.Sku = 64).
 */
export const SKU_PREFIX_MAX_LENGTH = 20;

/** Shelf / price labels printed after a purchase is received. */
export const LABEL_PRINTING = {
  /** Digits the order number is padded to in the print job's name: labels-PO-000123. */
  fileNumberDigits: 6,
  /** Most labels one print job takes (all lines together). */
  maxPerPrint: 1000,
  /**
   * Most items "Print labels" lists at once. More than this in stock is refused with a message before
   * anything is downloaded: that many rows froze the browser for minutes (regression B06).
   */
  maxItems: 1000,
  /** A roll of single 50 × 25 mm stickers (thermal label printers). */
  roll: { widthMm: 50, heightMm: 25 },
  /** An A4 sheet of 3 × 8 stickers, 70 × 37 mm each (the common 24-up sheet). */
  a4: { columns: 3, rows: 8, widthMm: 70, heightMm: 37 },
} as const;

/**
 * Browser errors sent to the server log (`POST /api/client-logs`, see `core/logging/`). The size
 * limits mirror the backend's `LogLimits` (Application/Common/Logging): change both together.
 */
export const CLIENT_LOGS = {
  /** Most errors in one report (`LogLimits.ClientErrorsPerBatch`). */
  maxPerBatch: 20,
  /** `LogLimits.ClientErrorMessageLength` / `ClientErrorStackLength` / `ClientErrorRouteLength` / `ClientErrorUserAgentLength`. */
  maxMessageLength: 1000,
  maxStackLength: 4000,
  maxRouteLength: 200,
  maxUserAgentLength: 300,
  /** Errors are gathered this long before one report goes out. */
  flushDelayMs: 2000,
  /** The same error (message + screen) is sent at most once in this window; repeats are counted. */
  dedupeWindowMs: 60_000,
  /** Most errors sent per `rateWindowMs`; more are dropped (a broken screen can throw in a loop). */
  maxPerMinute: 20,
  rateWindowMs: 60_000,
  /** Most errors kept while offline, sent when the server is back. */
  maxQueued: 20,
} as const;

/** Desktop edition: the trial banner shows this many days before the trial ends. */
export const LICENSE_WARNING_DAYS = 3;
