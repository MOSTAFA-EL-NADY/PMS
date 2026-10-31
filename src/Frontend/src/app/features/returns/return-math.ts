import { SalesOrderLine } from '../../core/models/pos.models';
import { round2 } from '../pos/state/sale-math';

/**
 * Refund PREVIEW for returning `quantity` units of a sale line, mirroring `SalesOrder.Return` on
 * the server: units refund at what was paid for them (tax included) and the last units take the
 * rest of the line. The server's figure is final — it knows exactly what earlier returns refunded,
 * while this assumes they were refunded at the plain per-unit rate.
 */
export function refundPreview(line: SalesOrderLine, quantity: number): number {
  if (quantity <= 0) return 0;
  const remaining = line.quantity - line.returnedQuantity;
  return quantity >= remaining
    ? round2(line.lineTotal - round2(line.lineTotal * line.returnedQuantity / line.quantity))
    : round2(line.lineTotal * quantity / line.quantity);
}

/** Units of a line that can still come back. */
export function returnable(line: SalesOrderLine): number {
  return Math.max(0, line.quantity - line.returnedQuantity);
}
