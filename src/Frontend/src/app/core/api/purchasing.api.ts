import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  ImportRowCodes, ImportRowMatch,
  PurchasableVariant, PurchaseOrder, PurchaseOrderFilter, PurchaseOrderSummary, PurchaseOrderTotals,
  ReceivePurchaseOrderRequest, RecordPurchaseInvoiceRequest, RecordPurchasePaymentRequest, SavePurchaseOrderRequest, SaveSupplierRequest, Supplier, SupplierFilter,
} from '../models/purchasing.models';
import { PAGE_SIZES } from '../config/app-constants';

@Injectable({ providedIn: 'root' })
export class SuppliersApi {
  private api = inject(ApiService);

  list(filter: SupplierFilter = {}): Observable<PagedResult<Supplier>> {
    return this.api.get<PagedResult<Supplier>>('suppliers', {
      ...filter,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? PAGE_SIZES.suppliers,
    });
  }

  /** Every supplier, active or not — for list filters. */
  all(): Observable<Supplier[]> {
    return this.api.getAll<Supplier>('suppliers');
  }

  /** Every active supplier — for the purchase order picker. */
  active(): Observable<Supplier[]> {
    return this.api.getAll<Supplier>('suppliers', { isActive: true });
  }

  create(request: SaveSupplierRequest): Observable<Supplier> {
    return this.api.post<Supplier>('suppliers', request);
  }

  update(id: string, request: SaveSupplierRequest): Observable<Supplier> {
    return this.api.put<Supplier>(`suppliers/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<Supplier> {
    return this.api.put<Supplier>(`suppliers/${id}/active`, { isActive });
  }
}

@Injectable({ providedIn: 'root' })
export class PurchaseOrdersApi {
  private api = inject(ApiService);

  /** Newest first. */
  list(filter: PurchaseOrderFilter = {}): Observable<PagedResult<PurchaseOrderSummary>> {
    return this.api.get<PagedResult<PurchaseOrderSummary>>('purchase-orders', {
      ...filter,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? PAGE_SIZES.purchaseOrders,
    });
  }

  /** Orders per status over the same filters as the list (status aside). */
  totals(filter: Omit<PurchaseOrderFilter, 'status' | 'page' | 'pageSize'> = {}): Observable<PurchaseOrderTotals> {
    return this.api.get<PurchaseOrderTotals>('purchase-orders/totals', { ...filter });
  }

  get(id: string): Observable<PurchaseOrder> {
    return this.api.get<PurchaseOrder>(`purchase-orders/${id}`);
  }

  /** Item picker: active variants by name / SKU / barcode, with their current cost. */
  variants(search: string): Observable<PagedResult<PurchasableVariant>> {
    return this.api.get<PagedResult<PurchasableVariant>>('purchase-orders/variants', {
      search: search || undefined, page: 1, pageSize: PAGE_SIZES.purchasePicker,
    });
  }

  /**
   * The active item a scanned barcode or typed SKU names. Fails with `PURCHASE.ITEM_NOT_FOUND`
   * (404) when none does — the screen then offers to create it.
   */
  lookup(code: string): Observable<PurchasableVariant> {
    return this.api.get<PurchasableVariant>('purchase-orders/variants/lookup', { code });
  }

  /**
   * Matches the rows of an imported invoice file to items for this supplier: one result per row,
   * in order (supplier code, then barcode, then SKU). At most `INVOICE_IMPORT.maxRows` rows.
   */
  matchImport(supplierId: string, rows: ImportRowCodes[]): Observable<ImportRowMatch[]> {
    return this.api.post<ImportRowMatch[]>('purchase-orders/invoices/import/match', { supplierId, rows });
  }

  /** Records a supplier's invoice: the order is created and received in full in one step. */
  recordInvoice(request: RecordPurchaseInvoiceRequest): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>('purchase-orders/invoices', request);
  }

  create(request: SavePurchaseOrderRequest): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>('purchase-orders', request);
  }

  update(id: string, request: SavePurchaseOrderRequest): Observable<PurchaseOrder> {
    return this.api.put<PurchaseOrder>(`purchase-orders/${id}`, request);
  }

  submit(id: string): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>(`purchase-orders/${id}/submit`, null);
  }

  cancel(id: string): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>(`purchase-orders/${id}/cancel`, null);
  }

  close(id: string, reason: string): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>(`purchase-orders/${id}/close`, { reason });
  }

  /** Money paid to the supplier; never more than what's left to pay. */
  recordPayment(id: string, request: RecordPurchasePaymentRequest): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>(`purchase-orders/${id}/payments`, request);
  }

  /** Takes a payment entered by mistake out of the paid total; it stays in the history as removed. */
  removePayment(id: string, paymentId: string): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>(`purchase-orders/${id}/payments/${paymentId}/remove`, null);
  }

  /** Stock goes up at the order's store; the server updates each item's cost price. */
  receive(id: string, request: ReceivePurchaseOrderRequest): Observable<PurchaseOrder> {
    return this.api.post<PurchaseOrder>(`purchase-orders/${id}/receipts`, request);
  }
}
