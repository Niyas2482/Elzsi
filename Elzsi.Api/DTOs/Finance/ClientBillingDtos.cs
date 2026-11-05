using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Finance;

// ================= client invoices =================

public class CreateClientInvoiceDto
{
    public long ProjectId { get; set; }
    public string? ClientReferenceNumber { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public string Description { get; set; } = "";
    public string? Notes { get; set; }
    public decimal Amount { get; set; }
    public decimal TaxPercent { get; set; }
}

public class UpdateClientInvoiceDto : CreateClientInvoiceDto
{
    // The ProjectId cannot change, but it is still sent back so the validator can check it.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CancelClientInvoiceDto
{
    public string Reason { get; set; } = "";
}

public class ClientInvoiceListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public long? ClientId { get; set; }
    public ClientInvoiceStatus? Status { get; set; }
    public bool? Overdue { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class ClientInvoiceDto
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public string? ClientReferenceNumber { get; set; }
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public long ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public string Description { get; set; } = "";
    public string? Notes { get; set; }
    public decimal Amount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal Outstanding { get; set; }
    public ClientInvoiceStatus Status { get; set; }
    public DateTime? PostedAt { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public long CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public List<ClientReceiptDto> Receipts { get; set; } = new();
    public bool CanEdit { get; set; }
    public bool CanPost { get; set; }
    public bool CanDiscard { get; set; }
    public bool CanCancel { get; set; }
    public bool CanReceive { get; set; }
}

// Summary of receivables (money the clients owe us).
public class ReceivableRowDto
{
    public long ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public int OpenInvoices { get; set; }
    public decimal Outstanding { get; set; }
    public decimal Overdue { get; set; }
}

public class ReceivablesDto
{
    public decimal TotalOutstanding { get; set; }
    public decimal TotalOverdue { get; set; }
    public int OpenInvoices { get; set; }
    public List<ReceivableRowDto> Clients { get; set; } = new();
}

// Per-project invoicing summary (useful for the budget page).
public class ProjectInvoicingSummaryDto
{
    public long ProjectId { get; set; }
    public decimal ApprovedBudget { get; set; }
    public decimal TotalInvoiced { get; set; }      // posted invoices only
    public decimal TotalReceived { get; set; }
    public decimal Remaining { get; set; }           // budget minus invoiced
}

// ================= client receipts =================

public class CreateClientReceiptDto
{
    public decimal Amount { get; set; }
    public DateOnly ReceiptDate { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public Guid? IdempotencyKey { get; set; }
}

public class CancelClientReceiptDto
{
    public string Reason { get; set; } = "";
}

public class ClientReceiptListQuery : PagedQuery
{
    public long? ClientId { get; set; }
    public long? InvoiceId { get; set; }
    public ClientReceiptStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class ClientReceiptDto
{
    public long Id { get; set; }
    public string ReceiptNumber { get; set; } = "";
    public long ClientInvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public long ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public string ProjectCode { get; set; } = "";
    public DateOnly ReceiptDate { get; set; }
    public decimal Amount { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public ClientReceiptStatus Status { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? ReceivedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanCancel { get; set; }
}