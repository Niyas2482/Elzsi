using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

public interface ISupplierBillService
{
    Task<PagedResult<SupplierBillDto>> ListAsync(SupplierBillListQuery q, CancellationToken ct);
    Task<SupplierBillDto> GetAsync(long id, CancellationToken ct);
    Task<List<BillableLineDto>> BillableAsync(long orderId, CancellationToken ct);
    Task<PayablesDto> PayablesAsync(CancellationToken ct);
    Task<SupplierBillDto> CreateAsync(long orderId, CreateSupplierBillDto dto, CancellationToken ct);
    Task<SupplierBillDto> UpdateAsync(long id, UpdateSupplierBillDto dto, CancellationToken ct);
    Task<SupplierBillDto> PostAsync(long id, CancellationToken ct);
    Task<SupplierBillDto> CancelAsync(long id, CancelSupplierBillDto dto, CancellationToken ct);
    Task DiscardAsync(long id, CancellationToken ct);
}