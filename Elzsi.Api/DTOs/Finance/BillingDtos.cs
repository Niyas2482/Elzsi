using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Finance;

// ================= bills =================

public class SupplierBillLineInput
{
    public long PurchaseOrderLineId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public abstract class SupplierBillBodyDto
{
    public string SupplierInvoiceNumber { get; set; } = "";
    public DateOnly BillDate { get; set; }
    public DateOnly? DueDate { get; set; }                  // empty = bill date + the order's payment terms
    public string? Notes { get; set; }
    public List<SupplierBillLineInput> Lines { get; set; } = new();
}

public class CreateSupplierBillDto : SupplierBillBodyDto { }

public class UpdateSupplierBillDto : SupplierBillBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CancelSupplierBillDto
{
    public string Reason { get; set; } = "";
}

public class SupplierBillListQuery : PagedQuery
{
    public long? SupplierId { get; set; }
    public long? ProjectId { get; set; }
    public long? PurchaseOrderId { get; set; }
    public SupplierBillStatus? Status { get; set; }
    public bool? Overdue { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class SupplierBillLineDto
{
    public long Id { get; set; }
    public long PurchaseOrderLineId { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal OrderPrice { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public class SupplierBillDto
{
    public long Id { get; set; }
    public string BillNumber { get; set; } = "";
    public string SupplierInvoiceNumber { get; set; } = "";
    public long PurchaseOrderId { get; set; }
    public string PoNumber { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public DateOnly BillDate { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public string? Notes { get; set; }
    public SupplierBillStatus Status { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal Outstanding { get; set; }                // what is still owed (0 for a draft or cancelled bill)
    public int LineCount { get; set; }
    public DateTime? PostedAt { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public long CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public List<SupplierBillLineDto> Lines { get; set; } = new();
    public List<SupplierPaymentDto> Payments { get; set; } = new();

    // Worked out by the server for the current user, so the screens never guess.
    public bool CanEdit { get; set; }
    public bool CanPost { get; set; }
    public bool CanDiscard { get; set; }
    public bool CanCancel { get; set; }
    public bool CanPay { get; set; }
}

// What can still be billed on an order: received, minus what is already on other bills.
public class BillableLineDto
{
    public long PurchaseOrderLineId { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public int UnitDecimals { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal BilledQuantity { get; set; }
    public decimal BillableQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
}

public class PayableRowDto
{
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public int OpenBills { get; set; }
    public decimal Outstanding { get; set; }
    public decimal Overdue { get; set; }
}

public class PayablesDto
{
    public decimal TotalOutstanding { get; set; }
    public decimal TotalOverdue { get; set; }
    public int OpenBills { get; set; }
    public List<PayableRowDto> Suppliers { get; set; } = new();
}

// ================= payments =================

public class CreateSupplierPaymentDto
{
    public decimal Amount { get; set; }
    public DateOnly PaymentDate { get; set; }
    public ExpensePaymentMode Mode { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public Guid? IdempotencyKey { get; set; }               // send the same key again to retry safely
}

public class CancelSupplierPaymentDto
{
    public string Reason { get; set; } = "";
}

public class SupplierPaymentListQuery : PagedQuery
{
    public long? SupplierId { get; set; }
    public long? BillId { get; set; }
    public SupplierPaymentStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class SupplierPaymentDto
{
    public long Id { get; set; }
    public string PaymentNumber { get; set; } = "";
    public long SupplierBillId { get; set; }
    public string BillNumber { get; set; } = "";
    public string SupplierInvoiceNumber { get; set; } = "";
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public string ProjectCode { get; set; } = "";
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public ExpensePaymentMode Mode { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public SupplierPaymentStatus Status { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? PaidByName { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool CanCancel { get; set; }
}