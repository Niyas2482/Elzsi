namespace Elzsi.Api.Entities;

public enum PurchaseOrderStatus : byte { Draft = 0, Approved = 1, PartiallyReceived = 2, Received = 3, Closed = 4, Cancelled = 5 }

public enum GoodsReceiptStatus : byte { Posted = 0, Cancelled = 1 }

public class PurchaseOrder
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string PoNumber { get; set; } = "";                 // generated, e.g. PO-000001

    public long PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public long ProjectId { get; set; }                        // copied from the request, so project scope is simple
    public Project Project { get; set; } = null!;

    public long SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;

    public long? QuotationId { get; set; }                     // the quotation the prices came from, if any
    public Quotation? Quotation { get; set; }

    public DateOnly OrderDate { get; set; }
    public DateOnly? ExpectedDeliveryDate { get; set; }
    public int PaymentTermsDays { get; set; }
    public string? Notes { get; set; }

    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public long? ClosedBy { get; set; }                        // who closed it short or cancelled it
    public DateTime? ClosedAt { get; set; }
    public string? ClosureNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<PurchaseOrderLine> Lines { get; set; } = new();
}

public class PurchaseOrderLine
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public long PurchaseRequestLineId { get; set; }
    public PurchaseRequestLine PurchaseRequestLine { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public long UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    public decimal OrderedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }              // everything accepted so far, across receipts
    public decimal RejectedQuantity { get; set; }              // everything rejected so far (information only)

    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    // Two receipts at the same moment cannot both take the last quantity.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class GoodsReceipt
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string GrnNumber { get; set; } = "";                // generated, e.g. GR-000001

    public long PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long LocationId { get; set; }                       // the store the goods went into
    public InventoryLocation Location { get; set; } = null!;

    public DateOnly ReceiptDate { get; set; }
    public string? DeliveryNoteNumber { get; set; }            // the supplier's challan number
    public string? Notes { get; set; }

    public GoodsReceiptStatus Status { get; set; } = GoodsReceiptStatus.Posted;
    public long? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public Guid? IdempotencyKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<GoodsReceiptLine> Lines { get; set; } = new();
}

public class GoodsReceiptLine
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long GoodsReceiptId { get; set; }
    public GoodsReceipt GoodsReceipt { get; set; } = null!;

    public long PurchaseOrderLineId { get; set; }
    public PurchaseOrderLine PurchaseOrderLine { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public long UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public string? RejectionReason { get; set; }
    public decimal UnitCost { get; set; }                      // the purchase price the stock was valued at

    // The stock movement this line created (empty when nothing was accepted).
    public long? StockMovementId { get; set; }
    public StockMovement? StockMovement { get; set; }
}