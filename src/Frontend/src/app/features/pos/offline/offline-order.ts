import { SalesOrder } from '../../../core/models/pos.models';
import { OfflineSale, OfflineSalesService } from '../../../core/offline/offline-sales.service';
import { lineTax, round2 } from '../state/sale-math';

/**
 * An offline sale shaped like the server's SalesOrder, so the success screen and the printed
 * receipt work unchanged. Totals use the same SaleMath the server will apply at sync; `number` is
 * the provisional reference until the server assigns the receipt number.
 */
export function offlineOrder(sale: OfflineSale): SalesOrder {
  const lines = sale.lines.map(l => {
    const net = round2(l.unitPrice * l.quantity);
    const taxAmount = lineTax(net, l.taxRatePercent);
    return {
      // Line ids are the server's: unknown until the sale syncs (an offline sale can't be returned).
      id: '', returnedQuantity: 0,
      variantId: l.variantId, productName: l.name, sku: l.sku, quantity: l.quantity,
      unitPrice: l.unitPrice, taxRatePercent: l.taxRatePercent, taxAmount, lineTotal: round2(net + taxAmount),
    };
  });
  const subTotal = round2(lines.reduce((sum, l) => sum + l.lineTotal - l.taxAmount, 0));
  const taxTotal = round2(lines.reduce((sum, l) => sum + l.taxAmount, 0));
  const payments = sale.payments.map(p => ({
    method: p.method,
    amount: p.amount,
    tenderedAmount: p.tenderedAmount ?? null,
    change: p.method === 'cash' && p.tenderedAmount ? round2(Math.max(0, p.tenderedAmount - p.amount)) : 0,
    reference: p.reference ?? null,
    paidAt: sale.transactionDateTime,
  }));

  return {
    id: sale.id,
    number: OfflineSalesService.reference(sale.id),
    storeId: sale.storeId,
    store: sale.store,
    cashier: sale.cashier,
    transactionDateTime: sale.transactionDateTime,
    status: 'PendingSync',
    subTotal,
    discountTotal: 0,
    taxTotal,
    totalAmount: round2(subTotal + taxTotal),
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
    payments,
  };
}
