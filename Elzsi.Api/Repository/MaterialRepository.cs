using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class MaterialRepository : IMaterialRepository
{
    private readonly AppDbContext _db;

    public MaterialRepository(AppDbContext db) => _db = db;

    // The balances a user may see: every warehouse, and the stores of his own projects. Admin sees all.
    private IQueryable<StockBalance> VisibleBalances(DataScope scope)
    {
        var query = _db.StockBalances.Where(b => b.OrganizationId == scope.OrganizationId);
        if (scope.IsAdmin) return query;

        var ids = scope.ProjectIds;
        return query.Where(b => b.Location.LocationType == LocationType.Warehouse ||
                                (b.Location.ProjectId != null && ids.Contains(b.Location.ProjectId.Value)));
    }

    private IQueryable<MaterialDto> ToDtos(IQueryable<Material> query, DataScope scope)
    {
        var visible = VisibleBalances(scope);
        return query.Select(m => new MaterialDto
        {
            Id = m.Id,
            MaterialCode = m.MaterialCode,
            Name = m.Name,
            CategoryId = m.CategoryId,
            CategoryName = m.Category.Name,
            UnitId = m.UnitId,
            UnitCode = m.Unit.Code,
            UnitDecimals = m.Unit.DecimalPlaces,
            StandardUnitCost = m.StandardUnitCost,
            MinimumStock = m.MinimumStock,
            Description = m.Description,
            IsActive = m.IsActive,
            TotalStock = visible.Where(b => b.MaterialId == m.Id).Sum(b => (decimal?)b.QuantityOnHand) ?? 0m,
            HasMovements = _db.StockMovements.Any(x => x.MaterialId == m.Id),
            RowVersion = m.RowVersion
        });
    }

    public async Task<PagedResult<MaterialDto>> SearchAsync(DataScope scope, MaterialListQuery q, CancellationToken ct)
    {
        var visible = VisibleBalances(scope);
        var active = q.IsActive ?? true;
        var query = _db.Materials.AsNoTracking().Where(m => m.OrganizationId == scope.OrganizationId && m.IsActive == active);

        if (q.CategoryId.HasValue) { var id = q.CategoryId.Value; query = query.Where(m => m.CategoryId == id); }

        if (q.LowStockOnly == true)
            query = query.Where(m => m.MinimumStock > 0 &&
                (visible.Where(b => b.MaterialId == m.Id).Sum(b => (decimal?)b.QuantityOnHand) ?? 0m) < m.MinimumStock);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(m => m.Name.Contains(s) || m.MaterialCode.Contains(s) || m.Category.Name.Contains(s));
        }

        IOrderedQueryable<Material> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("code", false) => query.OrderBy(m => m.MaterialCode),
            ("code", true) => query.OrderByDescending(m => m.MaterialCode),
            ("category", false) => query.OrderBy(m => m.Category.Name),
            ("category", true) => query.OrderByDescending(m => m.Category.Name),
            (_, true) => query.OrderByDescending(m => m.Name),
            _ => query.OrderBy(m => m.Name)
        };

        return await ToDtos(ordered.ThenBy(m => m.Id), scope).ToPagedAsync(q, ct);
    }

    public Task<MaterialDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToDtos(_db.Materials.AsNoTracking().Where(m => m.OrganizationId == scope.OrganizationId && m.Id == id), scope)
            .FirstOrDefaultAsync(ct);

    public Task<List<StockLevelDto>> StockLevelsAsync(long materialId, DataScope scope, CancellationToken ct) =>
        VisibleBalances(scope).AsNoTracking()
            .Where(b => b.MaterialId == materialId && b.QuantityOnHand > 0)
            .OrderBy(b => b.Location.LocationType).ThenBy(b => b.Location.Name)
            .Select(b => new StockLevelDto
            {
                LocationId = b.LocationId,
                LocationName = b.Location.Name,
                LocationType = b.Location.LocationType,
                ProjectCode = b.Location.Project != null ? b.Location.Project.ProjectCode : null,
                Quantity = b.QuantityOnHand
            })
            .ToListAsync(ct);

    public async Task<List<LowStockDto>> LowStockAsync(DataScope scope, CancellationToken ct)
    {
        var visible = VisibleBalances(scope);
        var rows = await _db.Materials.AsNoTracking()
            .Where(m => m.OrganizationId == scope.OrganizationId && m.IsActive && m.MinimumStock > 0)
            .Select(m => new
            {
                m.Id,
                m.MaterialCode,
                m.Name,
                Unit = m.Unit.Code,
                m.MinimumStock,
                Total = visible.Where(b => b.MaterialId == m.Id).Sum(b => (decimal?)b.QuantityOnHand) ?? 0m
            })
            .ToListAsync(ct);

        return rows
            .Where(r => r.Total < r.MinimumStock)
            .Select(r => new LowStockDto
            {
                MaterialId = r.Id,
                MaterialCode = r.MaterialCode,
                MaterialName = r.Name,
                UnitCode = r.Unit,
                MinimumStock = r.MinimumStock,
                TotalStock = r.Total,
                Shortfall = r.MinimumStock - r.Total
            })
            .OrderByDescending(r => r.Shortfall)
            .ToList();
    }

    public Task<Material?> GetEntityAsync(long id, long orgId, CancellationToken ct) =>
        _db.Materials.FirstOrDefaultAsync(m => m.Id == id && m.OrganizationId == orgId, ct);

    public Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.Materials.AnyAsync(m => m.OrganizationId == orgId && m.Name == name && (excludeId == null || m.Id != excludeId), ct);

    public Task<bool> CategoryUsableAsync(long orgId, long categoryId, long? keepCategoryId, CancellationToken ct) =>
        _db.MaterialCategories.AnyAsync(c => c.Id == categoryId && c.OrganizationId == orgId && (c.IsActive || c.Id == keepCategoryId), ct);

    public async Task<int?> UnitDecimalsAsync(long orgId, long unitId, long? keepUnitId, CancellationToken ct) =>
        await _db.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.Id == unitId && u.OrganizationId == orgId && (u.IsActive || u.Id == keepUnitId))
            .Select(u => (int?)u.DecimalPlaces)
            .FirstOrDefaultAsync(ct);

    public Task<bool> HasMovementsAsync(long materialId, CancellationToken ct) =>
        _db.StockMovements.AnyAsync(m => m.MaterialId == materialId, ct);

    public Task<bool> HasStockAsync(long materialId, CancellationToken ct) =>
        _db.StockBalances.AnyAsync(b => b.MaterialId == materialId && b.QuantityOnHand > 0, ct);

    public void Add(Material material) => _db.Materials.Add(material);

    public void SetOriginalRowVersion(Material material, byte[] rowVersion) =>
        _db.Entry(material).Property(m => m.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}