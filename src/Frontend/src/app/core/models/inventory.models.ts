export interface InventoryItem {
  id: string;
  variantId: string;
  productName: string;
  sku: string;
  category: string;
  onHand: number;
  reserved: number;
  available: number;
  reorderPoint: number;
  store: string;
  lastUpdated: string | null;
  status: 'in-stock' | 'low' | 'out';
  attributeValues: Record<string, string>;
}

export interface AdjustStockRequest {
  variantId: string;
  storeId: string;
  quantityChange: number;
  reason?: string;
}
