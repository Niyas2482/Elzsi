using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IPurchaseOrderRepository
{
    // ---- reads (all scoped to the user's projects) ----
    Task<PagedResult<PurchaseOrderDto>> SearchAsync(DataScope scope, PurchaseOrderListQuery q, CancellationToken ct);
    Task<PurchaseOrderDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<PurchaseOrder?> GetEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct);

    // ---- what the ordering rules need ----
    // How much of each request line is already on other orders (a closed order only counts what arrived).
    Task<Dictionary<long, decimal>> CommittedAsync(long requestId, long? excludeOrderId, CancellationToken ct);
    Task<int> ActiveOrderCountAsync(long requestId, long? excludeOrderId, CancellationToken ct);
    Task<int> PostedReceiptCountAsync(long orderId, CancellationToken ct);

    // ---- writes ----
    void Add(PurchaseOrder order);
    void Remove(PurchaseOrder order);
    void RemoveLine(PurchaseOrderLine line);
    void SetOriginalRowVersion(PurchaseOrder order, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}