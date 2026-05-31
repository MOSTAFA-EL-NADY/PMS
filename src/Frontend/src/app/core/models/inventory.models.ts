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
  storeId: string;
  store: string;
  lastUpdated: string | null;
  status: 'in-stock' | 'low' | 'out';
  attributeValues: Record<string, string>;
}

export interface Store {
  id: string;
  name: string;
  isWarehouse: boolean;
}

export interface StockableVariant {
  variantId: string;
  productName: string;
  sku: string;
}

export interface AdjustStockRequest {
  variantId: string;
  storeId: string;
  quantityChange: number;
  reason?: string;
}

export interface TransferLineRequest {
  variantId: string;
  quantity: number;
}

export interface CreateTransferRequest {
  sourceStoreId: string;
  destinationStoreId: string;
  notes?: string;
  items: TransferLineRequest[];
}
