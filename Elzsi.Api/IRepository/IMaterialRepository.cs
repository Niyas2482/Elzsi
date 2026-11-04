using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IMaterialRepository
{
    Task<PagedResult<MaterialDto>> SearchAsync(DataScope scope, MaterialListQuery q, CancellationToken ct);
    Task<MaterialDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<List<StockLevelDto>> StockLevelsAsync(long materialId, DataScope scope, CancellationToken ct);
    Task<List<LowStockDto>> LowStockAsync(DataScope scope, CancellationToken ct);
    Task<Material?> GetEntityAsync(long id, long orgId, CancellationToken ct);

    Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    Task<bool> CategoryUsableAsync(long orgId, long categoryId, long? keepCategoryId, CancellationToken ct);
    Task<int?> UnitDecimalsAsync(long orgId, long unitId, long? keepUnitId, CancellationToken ct);   // null = not usable
    Task<bool> HasMovementsAsync(long materialId, CancellationToken ct);
    Task<bool> HasStockAsync(long materialId, CancellationToken ct);

    void Add(Material material);
    void SetOriginalRowVersion(Material material, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}