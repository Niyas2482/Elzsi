using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public sealed record MaterialInfo(long Id, string Code, string Name, long UnitId, string UnitCode, int UnitDecimals, decimal StandardUnitCost, bool IsActive);
public sealed record LocationInfo(long Id, string Name, LocationType LocationType, long? ProjectId, bool IsActive);

public interface IStockRepository
{
    // ---- reads (scoped) ----
    Task<PagedResult<StockBalanceDto>> SearchBalancesAsync(DataScope scope, BalanceListQuery q, CancellationToken ct);
    Task<PagedResult<StockMovementDto>> SearchMovementsAsync(DataScope scope, MovementListQuery q, CancellationToken ct);
    Task<StockMovementDto?> GetMovementDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<StockMovement?> GetMovementEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<StockMovementDto?> GetByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct);
    Task<List<long>> ListIdsAsync(IQueryable<long> ids, CancellationToken ct);

    // ---- what the posting rules need ----
    Task<MaterialInfo?> GetMaterialAsync(long orgId, long id, CancellationToken ct);
    Task<Dictionary<long, LocationInfo>> GetLocationsAsync(long orgId, IReadOnlyCollection<long> ids, CancellationToken ct);
    Task<StockBalance?> GetBalanceAsync(long materialId, long locationId, CancellationToken ct);
    Task<decimal> BalanceQuantityAsync(long materialId, long locationId, CancellationToken ct);
    Task<bool> IsReversedAsync(long movementId, CancellationToken ct);

    // ---- writes (saved together by SaveAsync) ----
    void AddBalance(StockBalance balance);
    void AddMovement(StockMovement movement);
    Task SaveAsync(CancellationToken ct);
}