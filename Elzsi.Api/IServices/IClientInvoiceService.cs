using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

public sealed record ClientReceiptResult(ClientReceiptDto Receipt, bool Created);

public interface IClientInvoiceService
{
    Task<PagedResult<ClientInvoiceDto>> ListAsync(ClientInvoiceListQuery q, CancellationToken ct);
    Task<ClientInvoiceDto> GetAsync(long id, CancellationToken ct);
    Task<ReceivablesDto> ReceivablesAsync(CancellationToken ct);
    Task<ProjectInvoicingSummaryDto> ProjectSummaryAsync(long projectId, CancellationToken ct);
    Task<ClientInvoiceDto> CreateAsync(CreateClientInvoiceDto dto, CancellationToken ct);
    Task<ClientInvoiceDto> UpdateAsync(long id, UpdateClientInvoiceDto dto, CancellationToken ct);
    Task<ClientInvoiceDto> PostAsync(long id, CancellationToken ct);
    Task<ClientInvoiceDto> CancelAsync(long id, CancelClientInvoiceDto dto, CancellationToken ct);
    Task DiscardAsync(long id, CancellationToken ct);
    Task<PagedResult<ClientReceiptDto>> ListReceiptsAsync(ClientReceiptListQuery q, CancellationToken ct);
    Task<ClientReceiptResult> ReceiveAsync(long invoiceId, CreateClientReceiptDto dto, CancellationToken ct);
    Task<ClientReceiptDto> CancelReceiptAsync(long id, CancelClientReceiptDto dto, CancellationToken ct);
}