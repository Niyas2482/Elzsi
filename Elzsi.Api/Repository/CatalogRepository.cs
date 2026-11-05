using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class CatalogRepository : ICatalogRepository
{
    private readonly AppDbContext _db;

    public CatalogRepository(AppDbContext db) => _db = db;

    // ---------- units ----------

    public Task<List<UnitDto>> UnitsAsync(long orgId, bool includeInactive, CancellationToken ct) =>
        _db.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.OrganizationId == orgId && (includeInactive || u.IsActive))
            .OrderBy(u => u.Code)
            .Select(u => new UnitDto { Id = u.Id, Code = u.Code, Name = u.Name, DecimalPlaces = u.DecimalPlaces, IsActive = u.IsActive })
            .ToListAsync(ct);

    public Task<UnitOfMeasure?> GetUnitAsync(long id, long orgId, CancellationToken ct) =>
        _db.UnitsOfMeasure.FirstOrDefaultAsync(u => u.Id == id && u.OrganizationId == orgId, ct);

    public Task<bool> UnitCodeExistsAsync(long orgId, string code, long? excludeId, CancellationToken ct) =>
        _db.UnitsOfMeasure.AnyAsync(u => u.OrganizationId == orgId && u.Code == code && (excludeId == null || u.Id != excludeId), ct);

    public Task<bool> UnitHasMaterialsAsync(long unitId, bool activeOnly, CancellationToken ct) =>
        _db.Materials.AnyAsync(m => m.UnitId == unitId && (!activeOnly || m.IsActive), ct);

    public void AddUnit(UnitOfMeasure unit) => _db.UnitsOfMeasure.Add(unit);

    // ---------- categories ----------

    public Task<List<CategoryDto>> CategoriesAsync(long orgId, bool includeInactive, CancellationToken ct) =>
        _db.MaterialCategories.AsNoTracking()
            .Where(c => c.OrganizationId == orgId && (includeInactive || c.IsActive))
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                IsActive = c.IsActive,
                MaterialCount = _db.Materials.Count(m => m.CategoryId == c.Id && m.IsActive)
            })
            .ToListAsync(ct);

    public Task<MaterialCategory?> GetCategoryAsync(long id, long orgId, CancellationToken ct) =>
        _db.MaterialCategories.FirstOrDefaultAsync(c => c.Id == id && c.OrganizationId == orgId, ct);

    public Task<bool> CategoryNameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.MaterialCategories.AnyAsync(c => c.OrganizationId == orgId && c.Name == name && (excludeId == null || c.Id != excludeId), ct);

    public Task<bool> CategoryHasMaterialsAsync(long categoryId, bool activeOnly, CancellationToken ct) =>
        _db.Materials.AnyAsync(m => m.CategoryId == categoryId && (!activeOnly || m.IsActive), ct);

    public void AddCategory(MaterialCategory category) => _db.MaterialCategories.Add(category);

    // ---------- stores ----------

    private IQueryable<LocationDto> ToLocationDtos(IQueryable<InventoryLocation> query) =>
        query.Select(l => new LocationDto
        {
            Id = l.Id,
            Name = l.Name,
            LocationType = l.LocationType,
            ProjectId = l.ProjectId,
            ProjectCode = l.Project != null ? l.Project.ProjectCode : null,
            ProjectName = l.Project != null ? l.Project.ProjectName : null,
            IsActive = l.IsActive,
            StockLines = _db.StockBalances.Count(b => b.LocationId == l.Id && b.QuantityOnHand > 0)
        });

    // Admin: every store. Anyone else: the warehouses and the stores of his own projects.
    public Task<List<LocationDto>> LocationsAsync(DataScope scope, bool includeInactive, CancellationToken ct)
    {
        var query = _db.InventoryLocations.AsNoTracking()
            .Where(l => l.OrganizationId == scope.OrganizationId && (includeInactive || l.IsActive));

        if (!scope.IsAdmin)
        {
            var ids = scope.ProjectIds;
            query = query.Where(l => l.LocationType == LocationType.Warehouse ||
                                     (l.ProjectId != null && ids.Contains(l.ProjectId.Value)));
        }

        return ToLocationDtos(query.OrderBy(l => l.LocationType).ThenBy(l => l.Name)).ToListAsync(ct);
    }

    public Task<LocationDto?> GetLocationDtoAsync(long id, long orgId, CancellationToken ct) =>
        ToLocationDtos(_db.InventoryLocations.AsNoTracking().Where(l => l.Id == id && l.OrganizationId == orgId)).FirstOrDefaultAsync(ct);

    public Task<InventoryLocation?> GetLocationAsync(long id, long orgId, CancellationToken ct) =>
        _db.InventoryLocations.FirstOrDefaultAsync(l => l.Id == id && l.OrganizationId == orgId, ct);

    public Task<bool> LocationNameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.InventoryLocations.AnyAsync(l => l.OrganizationId == orgId && l.Name == name && (excludeId == null || l.Id != excludeId), ct);

    public Task<bool> LocationHasStockAsync(long locationId, CancellationToken ct) =>
        _db.StockBalances.AnyAsync(b => b.LocationId == locationId && b.QuantityOnHand > 0, ct);

    public Task<bool> LocationHasMovementsAsync(long locationId, CancellationToken ct) =>
        _db.StockMovements.AnyAsync(m => m.SourceLocationId == locationId || m.DestinationLocationId == locationId, ct);

    public void AddLocation(InventoryLocation location) => _db.InventoryLocations.Add(location);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}