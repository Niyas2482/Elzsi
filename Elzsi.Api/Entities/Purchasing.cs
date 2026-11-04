namespace Elzsi.Api.Entities;

public enum PurchaseRequestStatus : byte { Draft = 0, Submitted = 1, Approved = 2, Rejected = 3, Cancelled = 4, Ordered = 5 }

public enum PurchasePriority : byte { Normal = 0, Urgent = 1 }

public enum QuotationStatus : byte { Received = 0, Selected = 1 }

public class Supplier
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string Name { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Address { get; set; }
    public int PaymentTermsDays { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
}

public class PurchaseRequest
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string PrNumber { get; set; } = "";               // generated, e.g. PR-000001

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public DateOnly RequiredByDate { get; set; }
    public PurchasePriority Priority { get; set; } = PurchasePriority.Normal;
    public string? Notes { get; set; }

    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Draft;
    public DateTime? SubmittedAt { get; set; }
    public long? DecidedBy { get; set; }                      // who approved, rejected or cancelled
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }                       // the author
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<PurchaseRequestLine> Lines { get; set; } = new();
}

public class PurchaseRequestLine
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public long UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    public decimal Quantity { get; set; }
    public string? Note { get; set; }
}

public class Quotation
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string QuotationNumber { get; set; } = "";         // generated, e.g. QT-000001

    public long PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public long SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;

    public DateOnly QuotationDate { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public int? DeliveryDays { get; set; }
    public int? PaymentTermsDays { get; set; }
    public string? Notes { get; set; }

    public QuotationStatus Status { get; set; } = QuotationStatus.Received;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<QuotationLine> Lines { get; set; } = new();
}

public class QuotationLine
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long QuotationId { get; set; }
    public Quotation Quotation { get; set; } = null!;

    public long PurchaseRequestLineId { get; set; }
    public PurchaseRequestLine PurchaseRequestLine { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public decimal Quantity { get; set; }                      // copied from the request line, never typed in
    public decimal UnitPrice { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineAmount { get; set; }                    // quantity x price, rounded to 2 decimals
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}