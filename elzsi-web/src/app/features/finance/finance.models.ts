export type ExpenseStatus = 'Draft' | 'Submitted' | 'Approved' | 'Rejected' | 'Cancelled';
export type PaymentMode = 'Cash' | 'Bank' | 'Upi' | 'Cheque' | 'Card';
export type BillStatus = 'Draft' | 'Posted' | 'PartiallyPaid' | 'Paid' | 'Cancelled';
export type SupplierPaymentStatus = 'Posted' | 'Cancelled';
export type InvoiceStatus = 'Draft' | 'Posted' | 'PartiallyReceived' | 'Received' | 'Cancelled';
export type ClientReceiptStatus = 'Posted' | 'Cancelled';

// ---------- categories ----------
export interface ExpenseCategoryDto { id: number; name: string; isActive: boolean; expenseCount: number; }

// ---------- budgets ----------
export interface BudgetCategoryDto {
  categoryId: number; categoryName: string; categoryActive: boolean; hasBudget: boolean;
  budget: number; approved: number; pending: number; remaining: number; percentUsed: number; rowVersion: string | null;
}
export interface BudgetSummaryDto {
  projectId: number; projectCode: string; projectName: string; projectCompleted: boolean;
  approvedBudget: number; allocated: number; unallocated: number; totalApproved: number; totalPending: number;
  percentUsed: number; categories: BudgetCategoryDto[]; canEdit: boolean;
}
export interface BudgetRevisionDto {
  id: number; categoryId: number; categoryName: string; oldAmount: number; newAmount: number;
  reason: string; changedByName: string | null; changedAt: string;
}
export interface SetBudgetBody { amount: number; reason: string | null; rowVersion: string | null; }

// ---------- approval limits ----------
export interface ApprovalLimitDto { userId: number; userName: string; limit: number; updatedAt: string; }
export interface MyApprovalDto { isAdmin: boolean; limit: number | null; }
export interface UserLite { id: number; fullName?: string; email?: string; roles?: string[]; }

// ---------- expenses ----------
export interface ExpenseDto {
  id: number; expenseNumber: string; projectId: number; projectCode: string; projectName: string;
  projectCompleted: boolean; categoryId: number; categoryName: string; expenseDate: string;
  amount: number; description: string; vendor: string | null; paymentMode: PaymentMode;
  referenceNumber: string | null; status: ExpenseStatus; submittedAt: string | null;
  decidedByName: string | null; decidedAt: string | null; decisionNote: string | null;
  budgetOverridden: boolean; createdById: number; createdByName: string | null; createdAt: string;
  rowVersion: string; hasBudget: boolean; categoryBudget: number | null; categoryApproved: number | null;
  categoryRemaining: number | null; wouldExceedBudget: boolean;
  isMine: boolean; canEdit: boolean; canSubmit: boolean; canDiscard: boolean; canReopen: boolean;
  canCancel: boolean; canDecide: boolean; canOverride: boolean; cannotDecideReason: string | null;
}
export interface ExpenseBody {
  categoryId: number; expenseDate: string; amount: number; description: string;
  vendor: string | null; paymentMode: PaymentMode; referenceNumber: string | null;
}
export interface CreateExpenseBody extends ExpenseBody { projectId: number; }
export interface UpdateExpenseBody extends ExpenseBody { rowVersion: string; }

// ---------- supplier bills ----------
export interface BillableLineDto {
  purchaseOrderLineId: number; materialId: number; materialCode: string; materialName: string;
  unitCode: string; unitDecimals: number; orderedQuantity: number; receivedQuantity: number;
  billedQuantity: number; billableQuantity: number; unitPrice: number; taxPercent: number;
}
export interface BillLineInput { purchaseOrderLineId: number; quantity: number; unitPrice: number; }
export interface CreateBillBody {
  supplierInvoiceNumber: string; billDate: string; dueDate: string | null;
  notes: string | null; lines: BillLineInput[];
}
export interface UpdateBillBody extends CreateBillBody { rowVersion: string; }

export interface BillLineDto {
  id: number; purchaseOrderLineId: number; materialId: number; materialCode: string;
  materialName: string; unitCode: string; quantity: number; unitPrice: number; orderPrice: number;
  taxPercent: number; lineAmount: number; taxAmount: number; lineTotal: number;
}
export interface BillPaymentDto {
  id: number; paymentNumber: string; supplierBillId: number; billNumber: string;
  supplierInvoiceNumber: string; supplierId: number; supplierName: string; projectCode: string;
  paymentDate: string; amount: number; mode: PaymentMode; referenceNumber: string | null;
  notes: string | null; status: SupplierPaymentStatus; cancelledByName: string | null;
  cancelledAt: string | null; cancelReason: string | null; paidByName: string | null;
  createdAt: string; canCancel: boolean;
}
export interface BillDto {
  id: number; billNumber: string; supplierInvoiceNumber: string; purchaseOrderId: number;
  poNumber: string; projectId: number; projectCode: string; projectName: string;
  supplierId: number; supplierName: string; billDate: string; dueDate: string;
  isOverdue: boolean; notes: string | null; status: BillStatus;
  subTotal: number; taxTotal: number; grandTotal: number; paidAmount: number; outstanding: number;
  lineCount: number; postedAt: string | null; cancelledByName: string | null; cancelledAt: string | null;
  cancelReason: string | null; createdById: number; createdByName: string | null; createdAt: string;
  rowVersion: string; lines: BillLineDto[]; payments: BillPaymentDto[];
  canEdit: boolean; canPost: boolean; canDiscard: boolean; canCancel: boolean; canPay: boolean;
}
export interface PayableRowDto { supplierId: number; supplierName: string; openBills: number; outstanding: number; overdue: number; }
export interface PayablesDto { totalOutstanding: number; totalOverdue: number; openBills: number; suppliers: PayableRowDto[]; }
export interface CreatePaymentBody {
  amount: number; paymentDate: string; mode: PaymentMode; referenceNumber: string | null;
  notes: string | null; idempotencyKey: string;
}
export interface SupplierPaymentListDto {
  id: number; paymentNumber: string; supplierBillId: number; billNumber: string;
  supplierInvoiceNumber: string; supplierName: string; projectCode: string; paymentDate: string;
  amount: number; mode: PaymentMode; referenceNumber: string | null; status: SupplierPaymentStatus;
  paidByName: string | null; createdAt: string;
}

// ---------- client invoices ----------
export interface InvoiceLineInput { description: string; quantity: number; unitPrice: number; taxPercent: number; }
export interface CreateInvoiceBody {
  projectId: number; clientId: number; invoiceDate: string; dueDate: string | null;
  notes: string | null; lines: InvoiceLineInput[];
}
export interface UpdateInvoiceBody {
  invoiceDate: string; dueDate: string | null; notes: string | null;
  lines: InvoiceLineInput[]; rowVersion: string;
}
export interface InvoiceLineDto {
  id: number; description: string; quantity: number; unitPrice: number;
  taxPercent: number; lineAmount: number; taxAmount: number; lineTotal: number;
}
export interface ClientReceiptDto {
  id: number; receiptNumber: string; clientInvoiceId: number; invoiceNumber: string;
  clientId: number; clientName: string; projectCode: string; receiptDate: string;
  amount: number; mode: PaymentMode; referenceNumber: string | null; notes: string | null;
  status: ClientReceiptStatus; cancelledByName: string | null; cancelledAt: string | null;
  cancelReason: string | null; receivedByName: string | null; createdAt: string; canCancel: boolean;
}
export interface InvoiceDto {
  id: number; invoiceNumber: string; projectId: number; projectCode: string; projectName: string;
  clientId: number; clientName: string; invoiceDate: string; dueDate: string | null;
  isOverdue: boolean; notes: string | null; status: InvoiceStatus;
  subTotal: number; taxTotal: number; grandTotal: number; receivedAmount: number; outstanding: number;
  lineCount: number; postedAt: string | null; cancelledByName: string | null; cancelledAt: string | null;
  cancelReason: string | null; createdByName: string | null; createdAt: string;
  rowVersion: string; lines: InvoiceLineDto[]; receipts: ClientReceiptDto[];
  canEdit: boolean; canPost: boolean; canDiscard: boolean; canCancel: boolean; canReceive: boolean;
}
export interface ReceivableRowDto { clientId: number; clientName: string; openInvoices: number; outstanding: number; overdue: number; }
export interface ReceivablesDto { totalOutstanding: number; totalOverdue: number; openInvoices: number; clients: ReceivableRowDto[]; }
export interface CreateClientReceiptBody {
  amount: number; receiptDate: string; mode: PaymentMode; referenceNumber: string | null;
  notes: string | null; idempotencyKey: string;
}
export interface ClientReceiptListDto {
  id: number; receiptNumber: string; clientInvoiceId: number; invoiceNumber: string;
  clientName: string; projectCode: string; receiptDate: string;
  amount: number; mode: PaymentMode; referenceNumber: string | null; status: ClientReceiptStatus;
  receivedByName: string | null; createdAt: string;
}