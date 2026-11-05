using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IClientInvoiceRepository
{
    // ---- invoices ----
    Task<PagedResult<ClientInvoiceDto>> SearchAsync(DataScope scope, ClientInvoiceListQuery q, CancellationToken ct);
    Task<ClientInvoiceDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<ClientInvoice?> GetEntityAsync(long id, DataScope scope, CancellationToken ct);

    // Total already invoiced on a project (posted invoices, excluding a specific invoice when editing).
    Task<decimal> InvoicedTotalAsync(long projectId, long? excludeId, CancellationToken ct);

    Task<List<ReceivableRowDto>> ReceivablesAsync(DataScope scope, CancellationToken ct);
    Task<ProjectInvoicingSummaryDto> ProjectSummaryAsync(long projectId, CancellationToken ct);

    // ---- receipts ----
    Task<PagedResult<ClientReceiptDto>> SearchReceiptsAsync(DataScope scope, ClientReceiptListQuery q, CancellationToken ct);
    Task<ClientReceiptDto?> GetReceiptDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<ClientReceipt?> GetReceiptEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<long?> FindByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct);
    Task<List<ClientReceiptDto>> ReceiptsOfInvoiceAsync(long invoiceId, CancellationToken ct);

    // ---- writes ----
    void Add(ClientInvoice invoice);
    void Remove(ClientInvoice invoice);
    void AddReceipt(ClientReceipt receipt);
    void SetOriginalRowVersion(ClientInvoice invoice, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}