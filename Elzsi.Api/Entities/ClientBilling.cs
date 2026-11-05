namespace Elzsi.Api.Entities;

public enum ClientInvoiceStatus : byte { Draft = 0, Posted = 1, PartiallyReceived = 2, Received = 3, Cancelled = 4 }

public enum ClientReceiptStatus : byte { Posted = 0, Cancelled = 1 }

public class ClientInvoice
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string InvoiceNumber { get; set; } = "";          // generated, e.g. CI-000001
    public string? ClientReferenceNumber { get; set; }       // the client's own PO or reference

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long ClientId { get; set; }
    public Client Client { get; set; } = null!;

    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public string Description { get; set; } = "";
    public string? Notes { get; set; }

    public decimal Amount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ReceivedAmount { get; set; }

    public ClientInvoiceStatus Status { get; set; } = ClientInvoiceStatus.Draft;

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
}

public class ClientReceipt
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string ReceiptNumber { get; set; } = "";          // generated, e.g. CR-000001

    public long ClientInvoiceId { get; set; }
    public ClientInvoice ClientInvoice { get; set; } = null!;

    public DateOnly ReceiptDate { get; set; }
    public decimal Amount { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }

    public ClientReceiptStatus Status { get; set; } = ClientReceiptStatus.Posted;
    public long? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public Guid? IdempotencyKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
}