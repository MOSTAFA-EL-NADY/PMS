import { SalesOrder } from '../../../core/models/pos.models';
import { SaleDiscount } from '../../../core/models/pricing.models';
import { OfflineSale, OfflineSalesService } from '../../../core/offline/offline-sales.service';
import { lineTax, round2 } from '../state/sale-math';

/**
 * An offline sale shaped like the server's SalesOrder, so the success screen and the printed
 * receipt work unchanged. Totals use the same SaleMath the server will apply at sync; `number` is
 * the provisional reference until the server assigns the receipt number.
 */
export function offlineOrder(sale: OfflineSale): SalesOrder {
  const lines = sale.lines.map(l => {
    const gross = round2(l.unitPrice * l.quantity);
    const discountAmount = round2((l.discounts ?? []).reduce((sum, d) => sum + d.amount, 0) + (l.orderShare ?? 0));
    const net = round2(gross - discountAmount);
    const taxAmount = lineTax(net, l.taxRatePercent);
    return {
      // Line ids are the server's: unknown until the sale syncs (an offline sale can't be returned).
      id: '', returnedQuantity: 0,
      variantId: l.variantId, productName: l.name, sku: l.sku, quantity: l.quantity,
      unitPrice: l.unitPrice, taxRatePercent: l.taxRatePercent, taxAmount, discountAmount, lineTotal: round2(net + taxAmount),
    };
  });
  const subTotal = round2(sale.lines.reduce((sum, l) => sum + round2(l.unitPrice * l.quantity), 0));
  const discountTotal = round2(lines.reduce((sum, l) => sum + l.discountAmount, 0));
  const taxTotal = round2(lines.reduce((sum, l) => sum + l.taxAmount, 0));
  // Offline lines have no id until the server records them: their discounts point at the line's variant.
  const discounts: SaleDiscount[] = sale.lines.flatMap(l => (l.discounts ?? []).map(d => ({
    lineId: l.variantId, source: d.source, promotionId: d.promotionId, name: d.name, kind: d.kind, value: d.value, amount: d.amount, reason: d.reason,
  })));
  if (sale.orderDiscount)
    discounts.push({ lineId: null, source: 'order', kind: sale.orderDiscount.kind, value: sale.orderDiscount.value, amount: sale.orderDiscountAmount ?? 0, reason: sale.orderDiscount.reason });
  const payments = sale.payments.map(p => ({
    method: p.method,
    amount: p.amount,
    tenderedAmount: p.tenderedAmount ?? null,
    change: p.method === 'cash' && p.tenderedAmount ? round2(Math.max(0, p.tenderedAmount - p.amount)) : 0,
    reference: p.reference ?? null,
    paidAt: sale.transactionDateTime,
  }));

  const totalAmount = round2(subTotal - discountTotal + taxTotal);
  const paidTotal = round2(payments.reduce((sum, p) => sum + p.amount, 0));
  const balanceDue = round2(Math.max(0, totalAmount - paidTotal));
  return {
    id: sale.id,
    number: OfflineSalesService.reference(sale.id),
    storeId: sale.storeId,
    store: sale.store,
    storeAddress: sale.storeAddress ?? null,
    cashier: sale.cashier,
    transactionDateTime: sale.transactionDateTime,
    status: 'PendingSync',
    subTotal,
    discountTotal,
    taxTotal,
    totalAmount,
    paidTotal,
    balanceDue,
    paymentStatus: balanceDue > 0 ? 'PartiallyPaid' : 'Paid',
    changeDue: round2(payments.reduce((sum, p) => sum + p.change, 0)),
    voidableUntil: null,
    returnableUntil: null,
    refundedTotal: 0,
    customerId: sale.customerId ?? null,
    customer: sale.customer ?? null,
    // Points are worked out by the server when the sale syncs.
    pointsEarned: 0,
    customerPointsBalance: null,
    lines,
    discounts,
    payments,
  };
}
