namespace Elzsi.Api.Entities;

public enum SupplierBillStatus : byte { Draft = 0, Posted = 1, PartiallyPaid = 2, Paid = 3, Cancelled = 4 }

public enum SupplierPaymentStatus : byte { Posted = 0, Cancelled = 1 }

public class SupplierBill
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string BillNumber { get; set; } = "";                 // generated, e.g. BL-000001
    public string SupplierInvoiceNumber { get; set; } = "";      // the number on the supplier's own invoice

    public long PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public long ProjectId { get; set; }                           // copied from the order, so project scope is simple
    public Project Project { get; set; } = null!;

    public long SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;

    public DateOnly BillDate { get; set; }
    public DateOnly DueDate { get; set; }
    public string? Notes { get; set; }

    public SupplierBillStatus Status { get; set; } = SupplierBillStatus.Draft;

    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }                      // changed only together with a payment, in the same save

    public DateTime? PostedAt { get; set; }
    public long? PostedBy { get; set; }
    public long? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<SupplierBillLine> Lines { get; set; } = new();
}

public class SupplierBillLine
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long SupplierBillId { get; set; }
    public SupplierBill SupplierBill { get; set; } = null!;

    public long PurchaseOrderLineId { get; set; }
    public PurchaseOrderLine PurchaseOrderLine { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public long UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public class SupplierPayment
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string PaymentNumber { get; set; } = "";              // generated, e.g. PY-000001

    public long SupplierBillId { get; set; }
    public SupplierBill SupplierBill { get; set; } = null!;

    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }                  // the bank reference or cheque number
    public string? Notes { get; set; }

    public SupplierPaymentStatus Status { get; set; } = SupplierPaymentStatus.Posted;
    public long? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public Guid? IdempotencyKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
}