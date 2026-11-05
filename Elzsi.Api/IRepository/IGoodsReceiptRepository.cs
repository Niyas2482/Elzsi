using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IGoodsReceiptRepository
{
    Task<PagedResult<GoodsReceiptDto>> SearchAsync(DataScope scope, GoodsReceiptListQuery q, CancellationToken ct);
    Task<GoodsReceiptDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<GoodsReceipt?> GetEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct);
    Task<long?> FindByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct);
    Task<Dictionary<long, StockMovement>> GetMovementsAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    void Add(GoodsReceipt receipt);
    Task SaveAsync(CancellationToken ct);
}