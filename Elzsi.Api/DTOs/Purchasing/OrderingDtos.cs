using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Purchasing;

// ================= purchase orders =================

public class PurchaseOrderLineInput
{
    public long PurchaseRequestLineId { get; set; }
    public decimal Quantity { get; set; }
    public decimal? UnitPrice { get; set; }       // required unless the order is created from a quotation
    public decimal? TaxPercent { get; set; }
}

public abstract class PurchaseOrderBodyDto
{
    public DateOnly? ExpectedDeliveryDate { get; set; }
    public int PaymentTermsDays { get; set; }
    public string? Notes { get; set; }
    public List<PurchaseOrderLineInput> Lines { get; set; } = new();
}

public class CreatePurchaseOrderDto : PurchaseOrderBodyDto
{
    public long SupplierId { get; set; }
    public long? QuotationId { get; set; }        // when set, the prices of this quotation are used
}

public class UpdatePurchaseOrderDto : PurchaseOrderBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ClosePurchaseOrderDto
{
    public string Reason { get; set; } = "";
}

public class CancelPurchaseOrderDto
{
    public string Reason { get; set; } = "";
}

public class PurchaseOrderListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public long? SupplierId { get; set; }
    public long? PurchaseRequestId { get; set; }
    public PurchaseOrderStatus? Status { get; set; }
    public bool? Overdue { get; set; }
}

public class PurchaseOrderLineDto
{
    public long Id { get; set; }
    public long PurchaseRequestLineId { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public int UnitDecimals { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public decimal RemainingQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public class PurchaseOrderDto
{
    public long Id { get; set; }
    public string PoNumber { get; set; } = "";
    public long PurchaseRequestId { get; set; }
    public string PrNumber { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public long? QuotationId { get; set; }
    public string? QuotationNumber { get; set; }
    public DateOnly OrderDate { get; set; }
    public DateOnly? ExpectedDeliveryDate { get; set; }
    public bool IsOverdue { get; set; }
    public int PaymentTermsDays { get; set; }
    public string? Notes { get; set; }
    public PurchaseOrderStatus Status { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public int LineCount { get; set; }
    public int FullyReceivedLines { get; set; }
    public int ReceiptCount { get; set; }          // receipts that are still posted
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ClosedByName { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosureNote { get; set; }
    public long CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public List<PurchaseOrderLineDto> Lines { get; set; } = new();

    // Worked out by the server for the current user, so the screens never guess.
    public bool PricesHidden { get; set; }        // site managers see quantities, not prices
    public bool CanEdit { get; set; }
    public bool CanDiscard { get; set; }
    public bool CanApprove { get; set; }
    public bool CanCancel { get; set; }
    public bool CanClose { get; set; }
    public bool CanReceive { get; set; }
}

// What is still left to order on a purchase request.
public class OrderingLineDto
{
    public long PurchaseRequestLineId { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public int UnitDecimals { get; set; }
    public decimal RequestedQuantity { get; set; }
    public decimal CommittedQuantity { get; set; }
    public decimal RemainingQuantity { get; set; }
}

// ================= goods receipts =================

public class GoodsReceiptLineInput
{
    public long PurchaseOrderLineId { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public string? RejectionReason { get; set; }
}

public class CreateGoodsReceiptDto
{
    public long LocationId { get; set; }
    public DateOnly ReceiptDate { get; set; }
    public string? DeliveryNoteNumber { get; set; }
    public string? Notes { get; set; }
    public Guid? IdempotencyKey { get; set; }     // send the same key again to retry safely
    public List<GoodsReceiptLineInput> Lines { get; set; } = new();
}

public class CancelGoodsReceiptDto
{
    public string Reason { get; set; } = "";
}

public class GoodsReceiptListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public long? PurchaseOrderId { get; set; }
    public GoodsReceiptStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class GoodsReceiptLineDto
{
    public long Id { get; set; }
    public long PurchaseOrderLineId { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public string? RejectionReason { get; set; }
    public long? StockMovementId { get; set; }
}

public class GoodsReceiptDto
{
    public long Id { get; set; }
    public string GrnNumber { get; set; } = "";
    public long PurchaseOrderId { get; set; }
    public string PoNumber { get; set; } = "";
    public PurchaseOrderStatus PoStatus { get; set; }
    public string SupplierName { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public long LocationId { get; set; }
    public string LocationName { get; set; } = "";
    public DateOnly ReceiptDate { get; set; }
    public string? DeliveryNoteNumber { get; set; }
    public string? Notes { get; set; }
    public GoodsReceiptStatus Status { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public long ReceivedById { get; set; }
    public string? ReceivedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public int LineCount { get; set; }
    public int RejectedLines { get; set; }
    public List<GoodsReceiptLineDto> Lines { get; set; } = new();

    public bool CanCancel { get; set; }
}