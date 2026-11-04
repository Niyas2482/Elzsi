import { ExpenseStatus, PaymentMode } from './finance.models';

export const EXPENSE_STATUSES: ExpenseStatus[] = ['Draft', 'Submitted', 'Approved', 'Rejected', 'Cancelled'];

// Icons let a status be understood without relying on colour alone.
export const STATUS_META: Record<ExpenseStatus, { label: string; icon: string }> = {
  Draft: { label: 'Draft', icon: '✎' },
  Submitted: { label: 'Waiting for approval', icon: '◔' },
  Approved: { label: 'Approved', icon: '✔' },
  Rejected: { label: 'Rejected', icon: '✖' },
  Cancelled: { label: 'Cancelled', icon: '⊘' },
};

export const PAYMENT_MODES: { value: PaymentMode; label: string }[] = [
  { value: 'Cash', label: 'Cash' }, { value: 'Bank', label: 'Bank transfer' }, { value: 'Upi', label: 'UPI' },
  { value: 'Cheque', label: 'Cheque' }, { value: 'Card', label: 'Card' },
];
export const MODE_LABEL: Record<PaymentMode, string> = Object.fromEntries(PAYMENT_MODES.map((m) => [m.value, m.label])) as Record<PaymentMode, string>;

export const WINDOW_DAYS = 30;                  // someone without finance.manage can enter this many days back
export const MAX_AMOUNT = 10_000_000_000;

export const clean = (s: string): string | null => s.trim() || null;

/** True when the value has no more decimals than allowed. */
export function decimalsOk(value: number, places: number): boolean {
  const f = 10 ** places;
  return Math.abs(Math.round(value * f) / f - value) < 1e-9;
}