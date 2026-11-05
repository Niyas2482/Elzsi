using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;

namespace Elzsi.Api.IServices;

public interface IMaterialService
{
    Task<PagedResult<MaterialDto>> ListAsync(MaterialListQuery q, CancellationToken ct);
    Task<MaterialDetailDto> GetAsync(long id, CancellationToken ct);
    Task<List<LowStockDto>> LowStockAsync(CancellationToken ct);
    Task<MaterialDetailDto> CreateAsync(SaveMaterialDto dto, CancellationToken ct);
    Task<MaterialDetailDto> UpdateAsync(long id, UpdateMaterialDto dto, CancellationToken ct);
    Task SetActiveAsync(long id, bool active, CancellationToken ct);
}