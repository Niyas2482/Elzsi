using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

// Created = false means the same request key was sent before, and the earlier payment is returned.
public sealed record SupplierPaymentResult(SupplierPaymentDto Payment, bool Created);

public interface ISupplierPaymentService
{
    Task<PagedResult<SupplierPaymentDto>> ListAsync(SupplierPaymentListQuery q, CancellationToken ct);
    Task<SupplierPaymentDto> GetAsync(long id, CancellationToken ct);
    Task<SupplierPaymentResult> CreateAsync(long billId, CreateSupplierPaymentDto dto, CancellationToken ct);
    Task<SupplierPaymentDto> CancelAsync(long id, CancelSupplierPaymentDto dto, CancellationToken ct);
}