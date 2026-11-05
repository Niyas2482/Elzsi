import { BillStatus, ClientReceiptStatus, ExpenseStatus, InvoiceStatus, PaymentMode, SupplierPaymentStatus } from './finance.models';

export const EXPENSE_STATUSES: ExpenseStatus[] = ['Draft', 'Submitted', 'Approved', 'Rejected', 'Cancelled'];
export const BILL_STATUSES: BillStatus[] = ['Draft', 'Posted', 'PartiallyPaid', 'Paid', 'Cancelled'];
export const PAYMENT_STATUSES: SupplierPaymentStatus[] = ['Posted', 'Cancelled'];
export const INVOICE_STATUSES: InvoiceStatus[] = ['Draft', 'Posted', 'PartiallyReceived', 'Received', 'Cancelled'];
export const RECEIPT_STATUSES: ClientReceiptStatus[] = ['Posted', 'Cancelled'];

export const STATUS_META: Record<ExpenseStatus, { label: string; icon: string }> = {
  Draft: { label: 'Draft', icon: '✎' }, Submitted: { label: 'Waiting for approval', icon: '◔' },
  Approved: { label: 'Approved', icon: '✔' }, Rejected: { label: 'Rejected', icon: '✖' },
  Cancelled: { label: 'Cancelled', icon: '⊘' },
};
export const BILL_META: Record<BillStatus, { label: string; icon: string }> = {
  Draft: { label: 'Draft', icon: '✎' }, Posted: { label: 'Posted', icon: '◔' },
  PartiallyPaid: { label: 'Partly paid', icon: '◑' }, Paid: { label: 'Paid', icon: '✔' },
  Cancelled: { label: 'Cancelled', icon: '⊘' },
};
export const PAYMENT_META: Record<SupplierPaymentStatus, { label: string; icon: string }> = {
  Posted: { label: 'Posted', icon: '✔' }, Cancelled: { label: 'Cancelled', icon: '⊘' },
};
export const INVOICE_META: Record<InvoiceStatus, { label: string; icon: string }> = {
  Draft: { label: 'Draft', icon: '✎' }, Posted: { label: 'Posted', icon: '◔' },
  PartiallyReceived: { label: 'Partly received', icon: '◑' }, Received: { label: 'Received', icon: '✔' },
  Cancelled: { label: 'Cancelled', icon: '⊘' },
};
export const RECEIPT_META: Record<ClientReceiptStatus, { label: string; icon: string }> = {
  Posted: { label: 'Posted', icon: '✔' }, Cancelled: { label: 'Cancelled', icon: '⊘' },
};
export const PAYMENT_MODES: { value: PaymentMode; label: string }[] = [
  { value: 'Cash', label: 'Cash' }, { value: 'Bank', label: 'Bank transfer' },
  { value: 'Upi', label: 'UPI' }, { value: 'Cheque', label: 'Cheque' }, { value: 'Card', label: 'Card' },
];
export const MODE_LABEL: Record<PaymentMode, string> = Object.fromEntries(
  PAYMENT_MODES.map(m => [m.value, m.label])
) as Record<PaymentMode, string>;
export const WINDOW_DAYS = 30;
export const MAX_AMOUNT = 10_000_000_000;
export const clean = (s: string): string | null => s.trim() || null;
export const round2 = (n: number): number => Math.round((n + 1e-10) * 100) / 100;
export const newKey = (): string => crypto.randomUUID();

export const decimalsOk = (val: number | null | undefined, maxDecimals = 2): boolean => {
  if (val === null || val === undefined) return true;
  const str = val.toString();
  const parts = str.split('.');
  return parts.length < 2 || parts[1].length <= maxDecimals;
};