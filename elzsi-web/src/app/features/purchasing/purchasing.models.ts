export type RequestStatus = 'Draft' | 'Submitted' | 'Approved' | 'Rejected' | 'Cancelled' | 'Ordered';
export type Priority = 'Normal' | 'Urgent';
export type QuotationStatus = 'Received' | 'Selected';
export type OrderStatus = 'Draft' | 'Approved' | 'PartiallyReceived' | 'Received' | 'Closed' | 'Cancelled';
export type ReceiptStatus = 'Posted' | 'Cancelled';

// ---------- suppliers ----------
export interface SupplierDto {
  id: number; name: string; contactPerson: string | null; phone: string | null; email: string | null;
  gstNumber: string | null; panNumber: string | null; address: string | null;
  paymentTermsDays: number; isActive: boolean; quotationCount: number;
}
export interface SaveSupplierBody {
  name: string; contactPerson: string | null; phone: string | null; email: string | null;
  gstNumber: string | null; panNumber: string | null; address: string | null; paymentTermsDays: number;
}

// ---------- purchase requests ----------
export interface RequestLineDto {
  id: number; materialId: number; materialCode: string; materialName: string;
  unitCode: string; unitDecimals: number; quantity: number; note: string | null;
}
export interface RequestDto {
  id: number; prNumber: string; projectId: number; projectCode: string; projectName: string; projectCompleted: boolean;
  requiredByDate: string; priority: Priority; notes: string | null; status: RequestStatus;
  submittedAt: string | null; decidedByName: string | null; decidedAt: string | null; decisionNote: string | null;
  createdById: number; createdByName: string | null; createdAt: string;
  lineCount: number; quotationCount: number; rowVersion: string; lines: RequestLineDto[];
  isMine: boolean; canEdit: boolean; canSubmit: boolean; canDiscard: boolean; canReopen: boolean;
  canCancel: boolean; canDecide: boolean; canQuote: boolean;
}
export interface RequestLineInput { materialId: number; quantity: number; note: string | null; }
export interface RequestBody { requiredByDate: string; priority: Priority; notes: string | null; lines: RequestLineInput[]; }
export interface CreateRequestBody extends RequestBody { projectId: number; }
export interface UpdateRequestBody extends RequestBody { rowVersion: string; }

// ---------- quotations ----------
export interface QuotationLineDto {
  id: number; quotationId: number; purchaseRequestLineId: number; materialId: number; materialCode: string;
  materialName: string; unitCode: string; quantity: number; unitPrice: number; taxPercent: number;
  lineAmount: number; taxAmount: number; lineTotal: number;
}
export interface QuotationDto {
  id: number; quotationNumber: string; purchaseRequestId: number; prNumber: string; prStatus: RequestStatus;
  supplierId: number; supplierName: string; quotationDate: string; validUntil: string | null; isExpired: boolean;
  deliveryDays: number | null; paymentTermsDays: number | null; notes: string | null; status: QuotationStatus;
  subTotal: number; taxTotal: number; grandTotal: number; linesQuoted: number; totalLines: number;
  coversAllLines: boolean; rowVersion: string; lines: QuotationLineDto[];
  canEdit: boolean; canDelete: boolean; canSelect: boolean; canUnselect: boolean;
}
export interface QuotationLineInput { purchaseRequestLineId: number; unitPrice: number; taxPercent: number; }
export interface QuotationBody {
  quotationDate: string; validUntil: string | null; deliveryDays: number | null; paymentTermsDays: number | null;
  notes: string | null; lines: QuotationLineInput[];
}
export interface CreateQuotationBody extends QuotationBody { supplierId: number; }
export interface UpdateQuotationBody extends QuotationBody { rowVersion: string; }

export interface ComparisonQuote {
  quotationId: number; supplierId: number; unitPrice: number | null; taxPercent: number | null;
  lineTotal: number | null; isLowest: boolean;
}
export interface ComparisonLine {
  purchaseRequestLineId: number; materialCode: string; materialName: string; unitCode: string;
  quantity: number; quotes: ComparisonQuote[];
}
export interface ComparisonSupplier {
  quotationId: number; supplierId: number; supplierName: string; status: QuotationStatus;
  deliveryDays: number | null; paymentTermsDays: number | null; validUntil: string | null; isExpired: boolean;
  linesQuoted: number; totalLines: number; coversAllLines: boolean; grandTotal: number; isCheapest: boolean;
}
export interface Comparison {
  purchaseRequestId: number; prNumber: string; status: RequestStatus;
  lines: ComparisonLine[]; suppliers: ComparisonSupplier[]; cheapestQuotationId: number | null;
}

// ---------- purchase orders ----------
export interface OrderLineDto {
  id: number; purchaseRequestLineId: number; materialId: number; materialCode: string; materialName: string;
  unitCode: string; unitDecimals: number; orderedQuantity: number; acceptedQuantity: number; rejectedQuantity: number;
  remainingQuantity: number; unitPrice: number; taxPercent: number; lineAmount: number; taxAmount: number; lineTotal: number;
}
export interface OrderDto {
  id: number; poNumber: string; purchaseRequestId: number; prNumber: string;
  projectId: number; projectCode: string; projectName: string; projectCompleted: boolean;
  supplierId: number; supplierName: string; quotationId: number | null; quotationNumber: string | null;
  orderDate: string; expectedDeliveryDate: string | null; isOverdue: boolean; paymentTermsDays: number;
  notes: string | null; status: OrderStatus; subTotal: number; taxTotal: number; grandTotal: number;
  lineCount: number; fullyReceivedLines: number; receiptCount: number;
  approvedByName: string | null; approvedAt: string | null; closedByName: string | null; closedAt: string | null;
  closureNote: string | null; createdById: number; createdByName: string | null; createdAt: string;
  rowVersion: string; lines: OrderLineDto[];
  pricesHidden: boolean; canEdit: boolean; canDiscard: boolean; canApprove: boolean;
  canCancel: boolean; canClose: boolean; canReceive: boolean;
}
export interface OrderingLineDto {
  purchaseRequestLineId: number; materialId: number; materialCode: string; materialName: string;
  unitCode: string; unitDecimals: number; requestedQuantity: number; committedQuantity: number; remainingQuantity: number;
}
export interface OrderLineInput {
  purchaseRequestLineId: number; quantity: number; unitPrice: number | null; taxPercent: number | null;
}
export interface OrderBody {
  expectedDeliveryDate: string | null; paymentTermsDays: number; notes: string | null; lines: OrderLineInput[];
}
export interface CreateOrderBody extends OrderBody { supplierId: number; quotationId: number | null; }
export interface UpdateOrderBody extends OrderBody { rowVersion: string; }

// ---------- goods receipts ----------
export interface ReceiptLineDto {
  id: number; purchaseOrderLineId: number; materialId: number; materialCode: string; materialName: string;
  unitCode: string; acceptedQuantity: number; rejectedQuantity: number; rejectionReason: string | null;
  stockMovementId: number | null;
}
export interface ReceiptDto {
  id: number; grnNumber: string; purchaseOrderId: number; poNumber: string; poStatus: OrderStatus; supplierName: string;
  projectId: number; projectCode: string; projectName: string; projectCompleted: boolean;
  locationId: number; locationName: string; receiptDate: string; deliveryNoteNumber: string | null; notes: string | null;
  status: ReceiptStatus; cancelledByName: string | null; cancelledAt: string | null; cancelReason: string | null;
  receivedById: number; receivedByName: string | null; createdAt: string;
  lineCount: number; rejectedLines: number; lines: ReceiptLineDto[]; canCancel: boolean;
}
export interface ReceiptLineInput {
  purchaseOrderLineId: number; acceptedQuantity: number; rejectedQuantity: number; rejectionReason: string | null;
}
export interface CreateReceiptBody {
  locationId: number; receiptDate: string; deliveryNoteNumber: string | null; notes: string | null;
  idempotencyKey: string; lines: ReceiptLineInput[];
}