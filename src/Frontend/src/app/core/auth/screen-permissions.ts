/**
 * Which permission opens each screen (any one of the list), keyed by the route's first path
 * segment. Each list is what the screen's main API call needs (the `[RequiresPermission]` of its
 * query), so a screen is offered exactly when the API would answer it. Used by the route guard,
 * the sidebar and the start page. The API checks every request itself; this only shapes the UI.
 */
export const SCREEN_PERMISSIONS: Readonly<Record<string, readonly string[]>> = {
  dashboard: ['reports.sales'],
  pos: ['pos.sell'],
  sales: ['pos.sell', 'sales.view.all', 'reports.sales'],
  products: ['catalog.manage', 'pricing.manage', 'purchasing.manage'],
  inventory: ['inventory.view'],
  customers: ['customers.manage'],
  // A cashier opens Reports for the cashier report only (their own figures).
  reports: ['reports.sales', 'sales.view.all', 'pos.sell'],
  purchases: ['purchasing.manage'],
  suppliers: ['purchasing.manage'],
  pricing: ['pricing.manage'],
  returns: ['returns.create', 'sales.view.all', 'reports.sales'],
  users: ['users.manage'],
  categories: ['catalog.manage'],
  expenses: ['expenses.manage'],
  stores: ['stores.manage'],
  settings: ['settings.manage'],
};

/** Where a signed-in user starts: the first of these they may open. */
export const START_SCREENS = ['dashboard', 'pos', 'sales', 'inventory', 'customers', 'returns', 'products', 'purchases'] as const;

/** The screen (route segment) a path like `/customers/123` belongs to. */
export const screenOf = (path: string): string => path.replace(/^\//, '').split(/[/?#]/)[0];

/** Sees cost and margin, and the warnings when an item sells below its cost (`Permissions.Catalog.CostView`). */
export const COST_VIEW_PERMISSION = 'catalog.cost.view';
