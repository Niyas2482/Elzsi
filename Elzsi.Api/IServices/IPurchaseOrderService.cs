using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;

namespace Elzsi.Api.IServices;

public interface IPurchaseOrderService
{
    Task<PagedResult<PurchaseOrderDto>> ListAsync(PurchaseOrderListQuery q, CancellationToken ct);
    Task<PurchaseOrderDto> GetAsync(long id, CancellationToken ct);
    Task<List<OrderingLineDto>> RemainingAsync(long requestId, CancellationToken ct);
    Task<PurchaseOrderDto> CreateAsync(long requestId, CreatePurchaseOrderDto dto, CancellationToken ct);
    Task<PurchaseOrderDto> UpdateAsync(long id, UpdatePurchaseOrderDto dto, CancellationToken ct);
    Task<PurchaseOrderDto> ApproveAsync(long id, CancellationToken ct);
    Task<PurchaseOrderDto> CloseAsync(long id, ClosePurchaseOrderDto dto, CancellationToken ct);
    Task<PurchaseOrderDto> CancelAsync(long id, CancelPurchaseOrderDto dto, CancellationToken ct);
    Task DiscardAsync(long id, CancellationToken ct);
}