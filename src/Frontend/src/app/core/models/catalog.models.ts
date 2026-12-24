// API DTO shapes (mirror PMS.SharedKernel.Dtos). Ids are GUID strings.

export interface AttributeDto {
  key: string;
  label: string;
}

export interface CategoryDto {
  id: string;
  name: string;
  attributes: AttributeDto[];
}

export interface ProductMedia {
  id: string;
  productId: string;
  /** Root-relative and auth-protected — display it with the `mediaSrc` pipe, never as a plain src. */
  url: string;
  isPrimary: boolean;
  mediaType?: string;
}

/**
 * One row of the products grid — a single active VARIANT, not a product. A four-size product
 * yields four rows. `id` is the parent product (what Edit opens) and repeats across rows;
 * `variantId` is the row's unique key.
 */
export interface ProductListItem {
  id: string;
  variantId: string;
  name: string;
  sku: string;
  category: string;
  /** This variant's selling price. */
  price: number;
  /** The selling price before its last change, and when it changed (ISO); null until it first changes. */
  previousPrice?: number | null;
  priceChangedAt?: string | null;
  /** Weighted-average cost; null for a user without `catalog.cost.view`. */
  cost: number | null;
  /** (price − cost) ÷ price × 100, from the server; null without cost view or with no cost entered. */
  marginPercent: number | null;
  /** The server's verdict: the price is below the cost. Null without cost view. */
  belowCost: boolean | null;
  isPrimary: boolean;
  /** False only on the row of a product with no sellable variant left (listed so it can be opened and turned back on). */
  isSellable: boolean;
  /** Active variants on the parent product — context for a repeated name. */
  variantCount: number;
  barcode?: string;
  status: 'active' | 'draft';
  attributeValues: Record<string, string>;
  /** Units on hand in the branch picked, or across every branch. */
  stock: number | null;
  /**
   * From the server, per branch against that branch's reorder point (as on the inventory page):
   * one branch → its status; every branch → `out` when out everywhere, `low` when low or out in any.
   */
  stockStatus: 'in-stock' | 'low' | 'out' | null;
  /** Branches judged, and how many of them are low / out. */
  storeCount: number;
  lowStoreCount: number;
  outStoreCount: number;
  imageUrl?: string;
}

export interface ProductVariant {
  id: string;
  sku: string;
  barcode?: string;
  costPrice: number;
  sellingPrice: number;
  isPrimary: boolean;
  isActive: boolean;
  attributeValues: Record<string, string>;
}

export interface ProductDetail {
  id: string;
  name: string;
  description?: string;
  categoryId: string;
  category: string;
  baseCost: number;
  basePrice: number;
  status: 'active' | 'draft';
  variants: ProductVariant[];
  media: ProductMedia[];
}

/** A variant in a save payload. `id` is omitted for a newly generated row. */
export interface SaveVariantRequest {
  id?: string;
  sku: string;
  barcode?: string;
  costPrice: number;
  sellingPrice: number;
  isPrimary: boolean;
  isActive: boolean;
  attributeValues: Record<string, string>;
}

export interface SaveProductRequest {
  name: string;
  description?: string;
  category: string;
  price: number;
  cost: number;
  status: string;
  /** Authoritative variant set. Variants omitted from this list are deactivated server-side. */
  variants: SaveVariantRequest[];
  /** Legacy single-variant fallback, used only when `variants` is empty. */
  sku?: string;
  barcode?: string;
  attributeValues?: Record<string, string>;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

/** One page of a bulk (cursor) list: pass `next` back as `cursor`; null on the last page. */
export interface CursorPage<T> {
  items: T[];
  next: string | null;
}

/** The products list's price-check filter (mirrors `ProductManagement/Common/PriceChecks`). */
export const PRICE_CHECK_BELOW_COST = 'below-cost';

/** How many items "Print labels" would list (`LabelSummaryDto`), counted by the server. */
export interface LabelSummary {
  itemCount: number;
  /** Those with units on hand at the store asked for. */
  inStockItemCount: number;
}
