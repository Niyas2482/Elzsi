using Elzsi.Api.DTOs.Inventory;

namespace Elzsi.Api.IServices;

public interface ICatalogService
{
    Task<List<UnitDto>> UnitsAsync(bool includeInactive, CancellationToken ct);
    Task<UnitDto> CreateUnitAsync(SaveUnitDto dto, CancellationToken ct);
    Task<UnitDto> UpdateUnitAsync(long id, SaveUnitDto dto, CancellationToken ct);
    Task SetUnitActiveAsync(long id, bool active, CancellationToken ct);

    Task<List<CategoryDto>> CategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<CategoryDto> CreateCategoryAsync(SaveCategoryDto dto, CancellationToken ct);
    Task<CategoryDto> UpdateCategoryAsync(long id, SaveCategoryDto dto, CancellationToken ct);
    Task SetCategoryActiveAsync(long id, bool active, CancellationToken ct);

    Task<List<LocationDto>> LocationsAsync(bool includeInactive, CancellationToken ct);
    Task<LocationDto> CreateLocationAsync(SaveLocationDto dto, CancellationToken ct);
    Task<LocationDto> UpdateLocationAsync(long id, SaveLocationDto dto, CancellationToken ct);
    Task SetLocationActiveAsync(long id, bool active, CancellationToken ct);
}