import { OrderStatus, ReceiptStatus, RequestStatus } from './purchasing.models';

export type BadgeKind = 'request' | 'quotation' | 'order' | 'receipt' | 'priority';

// Icons let a status be understood without relying on colour alone.
export const BADGE: Record<BadgeKind, Record<string, { label: string; icon: string }>> = {
  request: {
    Draft: { label: 'Draft', icon: '✎' }, Submitted: { label: 'Submitted', icon: '◔' }, Approved: { label: 'Approved', icon: '✔' },
    Rejected: { label: 'Rejected', icon: '✖' }, Cancelled: { label: 'Cancelled', icon: '⊘' }, Ordered: { label: 'Ordered', icon: '⇢' },
  },
  quotation: { Received: { label: 'Received', icon: '✉' }, Selected: { label: 'Selected', icon: '★' } },
  order: {
    Draft: { label: 'Draft', icon: '✎' }, Approved: { label: 'Approved', icon: '✔' }, PartiallyReceived: { label: 'Partly received', icon: '◐' },
    Received: { label: 'Received', icon: '✔' }, Closed: { label: 'Closed short', icon: '■' }, Cancelled: { label: 'Cancelled', icon: '⊘' },
  },
  receipt: { Posted: { label: 'Posted', icon: '✔' }, Cancelled: { label: 'Cancelled', icon: '⊘' } },
  priority: { Normal: { label: 'Normal', icon: '' }, Urgent: { label: 'Urgent', icon: '⚑' } },
};

export const REQUEST_STATUSES: RequestStatus[] = ['Draft', 'Submitted', 'Approved', 'Rejected', 'Cancelled', 'Ordered'];
export const ORDER_STATUSES: OrderStatus[] = ['Draft', 'Approved', 'PartiallyReceived', 'Received', 'Closed', 'Cancelled'];
export const RECEIPT_STATUSES: ReceiptStatus[] = ['Posted', 'Cancelled'];

export const DEFAULT_GST = 18;

const round2 = (n: number) => Math.round(n * 100 + 1e-7) / 100;

/** The same sums the server makes. The server's figure is the final one. */
export function lineAmounts(quantity: number, unitPrice: number, taxPercent: number) {
  const amount = round2(quantity * unitPrice);
  const tax = round2((amount * taxPercent) / 100);
  return { amount, tax, total: amount + tax };
}

export const clean = (s: string): string | null => s.trim() || null;