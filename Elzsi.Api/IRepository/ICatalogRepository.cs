using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

// Units, categories and stores: the setup data stock depends on.
public interface ICatalogRepository
{
    // ---- units ----
    Task<List<UnitDto>> UnitsAsync(long orgId, bool includeInactive, CancellationToken ct);
    Task<UnitOfMeasure?> GetUnitAsync(long id, long orgId, CancellationToken ct);
    Task<bool> UnitCodeExistsAsync(long orgId, string code, long? excludeId, CancellationToken ct);
    Task<bool> UnitHasMaterialsAsync(long unitId, bool activeOnly, CancellationToken ct);
    void AddUnit(UnitOfMeasure unit);

    // ---- categories ----
    Task<List<CategoryDto>> CategoriesAsync(long orgId, bool includeInactive, CancellationToken ct);
    Task<MaterialCategory?> GetCategoryAsync(long id, long orgId, CancellationToken ct);
    Task<bool> CategoryNameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    Task<bool> CategoryHasMaterialsAsync(long categoryId, bool activeOnly, CancellationToken ct);
    void AddCategory(MaterialCategory category);

    // ---- stores ----
    Task<List<LocationDto>> LocationsAsync(DataScope scope, bool includeInactive, CancellationToken ct);
    Task<LocationDto?> GetLocationDtoAsync(long id, long orgId, CancellationToken ct);
    Task<InventoryLocation?> GetLocationAsync(long id, long orgId, CancellationToken ct);
    Task<bool> LocationNameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    Task<bool> LocationHasStockAsync(long locationId, CancellationToken ct);
    Task<bool> LocationHasMovementsAsync(long locationId, CancellationToken ct);
    void AddLocation(InventoryLocation location);

    Task SaveAsync(CancellationToken ct);
}