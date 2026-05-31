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

export interface ProductListItem {
  id: string;
  name: string;
  sku: string;
  category: string;
  price: number;
  cost: number;
  variantCount: number;
  barcode?: string;
  status: 'active' | 'draft';
  attributeValues: Record<string, string>;
  stock: number | null;
}

export interface SaveProductRequest {
  name: string;
  description?: string;
  category: string;
  sku: string;
  barcode?: string;
  price: number;
  cost: number;
  status: string;
  attributeValues: Record<string, string>;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
