using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Purchasing;

// ---------- suppliers ----------

public class SupplierListQuery : PagedQuery
{
    public bool? IsActive { get; set; }
}

public class SaveSupplierDto
{
    public string Name { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Address { get; set; }
    public int PaymentTermsDays { get; set; }
}

public class SupplierDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Address { get; set; }
    public int PaymentTermsDays { get; set; }
    public bool IsActive { get; set; }
    public int QuotationCount { get; set; }
}

// ---------- purchase requests ----------

public class PurchaseRequestLineInput
{
    public long MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public string? Note { get; set; }
}

public abstract class PurchaseRequestBodyDto
{
    public DateOnly RequiredByDate { get; set; }
    public PurchasePriority Priority { get; set; } = PurchasePriority.Normal;
    public string? Notes { get; set; }
    public List<PurchaseRequestLineInput> Lines { get; set; } = new();
}

public class CreatePurchaseRequestDto : PurchaseRequestBodyDto
{
    public long ProjectId { get; set; }
}

public class UpdatePurchaseRequestDto : PurchaseRequestBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class DecidePurchaseRequestDto
{
    public string? Note { get; set; }
}

public class RejectPurchaseRequestDto
{
    public string Note { get; set; } = "";
}

public class CancelPurchaseRequestDto
{
    public string Reason { get; set; } = "";
}

public class PurchaseRequestListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public PurchaseRequestStatus? Status { get; set; }
    public bool? Mine { get; set; }
}

public class PurchaseRequestLineDto
{
    public long Id { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public int UnitDecimals { get; set; }
    public decimal Quantity { get; set; }
    public string? Note { get; set; }
}

public class PurchaseRequestDto
{
    public long Id { get; set; }
    public string PrNumber { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public DateOnly RequiredByDate { get; set; }
    public PurchasePriority Priority { get; set; }
    public string? Notes { get; set; }
    public PurchaseRequestStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? DecidedByName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public long CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public int LineCount { get; set; }
    public int QuotationCount { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public List<PurchaseRequestLineDto> Lines { get; set; } = new();

    // Worked out by the server for the current user, so the screens never guess.
    public bool IsMine { get; set; }
    public bool CanEdit { get; set; }
    public bool CanSubmit { get; set; }
    public bool CanDiscard { get; set; }
    public bool CanReopen { get; set; }
    public bool CanCancel { get; set; }
    public bool CanDecide { get; set; }
    public bool CanQuote { get; set; }
}

// ---------- quotations ----------

public class QuotationLineInput
{
    public long PurchaseRequestLineId { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
}

public abstract class QuotationBodyDto
{
    public DateOnly QuotationDate { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public int? DeliveryDays { get; set; }
    public int? PaymentTermsDays { get; set; }
    public string? Notes { get; set; }
    public List<QuotationLineInput> Lines { get; set; } = new();
}

public class CreateQuotationDto : QuotationBodyDto
{
    public long SupplierId { get; set; }
}

public class UpdateQuotationDto : QuotationBodyDto
{
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class QuotationLineDto
{
    public long Id { get; set; }
    public long QuotationId { get; set; }
    public long PurchaseRequestLineId { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public class QuotationDto
{
    public long Id { get; set; }
    public string QuotationNumber { get; set; } = "";
    public long PurchaseRequestId { get; set; }
    public string PrNumber { get; set; } = "";
    public PurchaseRequestStatus PrStatus { get; set; }
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public DateOnly QuotationDate { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public bool IsExpired { get; set; }
    public int? DeliveryDays { get; set; }
    public int? PaymentTermsDays { get; set; }
    public string? Notes { get; set; }
    public QuotationStatus Status { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public int LinesQuoted { get; set; }
    public int TotalLines { get; set; }
    public bool CoversAllLines { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public List<QuotationLineDto> Lines { get; set; } = new();

    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanSelect { get; set; }
    public bool CanUnselect { get; set; }
}

// ---------- the side-by-side comparison ----------

public class ComparisonQuoteDto
{
    public long QuotationId { get; set; }
    public long SupplierId { get; set; }
    public decimal? UnitPrice { get; set; }       // empty when that supplier did not quote this line
    public decimal? TaxPercent { get; set; }
    public decimal? LineTotal { get; set; }
    public bool IsLowest { get; set; }
}

public class ComparisonLineDto
{
    public long PurchaseRequestLineId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public List<ComparisonQuoteDto> Quotes { get; set; } = new();   // same order as Suppliers
}

public class ComparisonSupplierDto
{
    public long QuotationId { get; set; }
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public QuotationStatus Status { get; set; }
    public int? DeliveryDays { get; set; }
    public int? PaymentTermsDays { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public bool IsExpired { get; set; }
    public int LinesQuoted { get; set; }
    public int TotalLines { get; set; }
    public bool CoversAllLines { get; set; }
    public decimal GrandTotal { get; set; }
    public bool IsCheapest { get; set; }          // cheapest of the quotations that cover every line and are not expired
}

public class ComparisonDto
{
    public long PurchaseRequestId { get; set; }
    public string PrNumber { get; set; } = "";
    public PurchaseRequestStatus Status { get; set; }
    public List<ComparisonLineDto> Lines { get; set; } = new();
    public List<ComparisonSupplierDto> Suppliers { get; set; } = new();
    public long? CheapestQuotationId { get; set; }
}