using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class StockRepository : IStockRepository
{
    private readonly AppDbContext _db;

    public StockRepository(AppDbContext db) => _db = db;

    // ---------- scope ----------

    // Balances: every warehouse, and the stores of the user's own projects. Admin sees all.
    private IQueryable<StockBalance> VisibleBalances(DataScope scope)
    {
        var query = _db.StockBalances.Where(b => b.OrganizationId == scope.OrganizationId);
        if (scope.IsAdmin) return query;

        var ids = scope.ProjectIds;
        return query.Where(b => b.Location.LocationType == LocationType.Warehouse ||
                                (b.Location.ProjectId != null && ids.Contains(b.Location.ProjectId.Value)));
    }

    // Movements: a manager sees a movement of his projects or one that touches his own store.
    private IQueryable<StockMovement> Scoped(DataScope scope)
    {
        var query = _db.StockMovements.Where(m => m.OrganizationId == scope.OrganizationId);
        if (scope.IsAdmin) return query;

        var ids = scope.ProjectIds;
        return query.Where(m =>
            (m.ProjectId != null && ids.Contains(m.ProjectId.Value)) ||
            (m.SourceLocation != null && m.SourceLocation.ProjectId != null && ids.Contains(m.SourceLocation.ProjectId.Value)) ||
            (m.DestinationLocation != null && m.DestinationLocation.ProjectId != null && ids.Contains(m.DestinationLocation.ProjectId.Value)));
    }

    private IQueryable<StockMovementDto> ToDtos(IQueryable<StockMovement> query) =>
        query.Select(m => new StockMovementDto
        {
            Id = m.Id,
            MaterialId = m.MaterialId,
            MaterialCode = m.Material.MaterialCode,
            MaterialName = m.Material.Name,
            UnitCode = m.Unit.Code,
            MovementType = m.MovementType,
            Quantity = m.Quantity,
            SourceLocationId = m.SourceLocationId,
            SourceLocationName = m.SourceLocation != null ? m.SourceLocation.Name : null,
            DestinationLocationId = m.DestinationLocationId,
            DestinationLocationName = m.DestinationLocation != null ? m.DestinationLocation.Name : null,
            ProjectId = m.ProjectId,
            ProjectCode = m.Project != null ? m.Project.ProjectCode : null,
            TransactionDate = m.TransactionDate,
            PostedAt = m.PostedAt,
            Reference = m.Reference,
            ReferenceType = m.ReferenceType,
            Reason = m.Reason,
            CountedQuantity = m.CountedQuantity,
            SystemQuantity = m.SystemQuantity,
            ReversesMovementId = m.ReversesMovementId,
            IsReversed = _db.StockMovements.Any(r => r.ReversesMovementId == m.Id),
            PostedByName = _db.Users.Where(u => u.Id == m.CreatedBy).Select(u => u.FullName).FirstOrDefault()
        });

    // ---------- reads ----------

    public async Task<PagedResult<StockBalanceDto>> SearchBalancesAsync(DataScope scope, BalanceListQuery q, CancellationToken ct)
    {
        var query = VisibleBalances(scope).AsNoTracking().Where(b => b.QuantityOnHand > 0);

        if (q.MaterialId.HasValue) { var id = q.MaterialId.Value; query = query.Where(b => b.MaterialId == id); }
        if (q.LocationId.HasValue) { var id = q.LocationId.Value; query = query.Where(b => b.LocationId == id); }
        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(b => b.Location.ProjectId == id); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(b => b.Material.Name.Contains(s) || b.Material.MaterialCode.Contains(s) || b.Location.Name.Contains(s));
        }

        IOrderedQueryable<StockBalance> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("location", false) => query.OrderBy(b => b.Location.Name),
            ("location", true) => query.OrderByDescending(b => b.Location.Name),
            ("quantity", false) => query.OrderBy(b => b.QuantityOnHand),
            ("quantity", true) => query.OrderByDescending(b => b.QuantityOnHand),
            (_, true) => query.OrderByDescending(b => b.Material.Name),
            _ => query.OrderBy(b => b.Material.Name)
        };

        return await ordered.ThenBy(b => b.Location.Name)
            .Select(b => new StockBalanceDto
            {
                MaterialId = b.MaterialId,
                MaterialCode = b.Material.MaterialCode,
                MaterialName = b.Material.Name,
                CategoryName = b.Material.Category.Name,
                UnitCode = b.Material.Unit.Code,
                LocationId = b.LocationId,
                LocationName = b.Location.Name,
                LocationType = b.Location.LocationType,
                ProjectCode = b.Location.Project != null ? b.Location.Project.ProjectCode : null,
                Quantity = b.QuantityOnHand,
                MinimumStock = b.Material.MinimumStock
            })
            .ToPagedAsync(q, ct);
    }

    public async Task<PagedResult<StockMovementDto>> SearchMovementsAsync(DataScope scope, MovementListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        if (q.MaterialId.HasValue) { var id = q.MaterialId.Value; query = query.Where(m => m.MaterialId == id); }
        if (q.LocationId.HasValue) { var id = q.LocationId.Value; query = query.Where(m => m.SourceLocationId == id || m.DestinationLocationId == id); }
        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(m => m.ProjectId == id); }
        if (q.Type.HasValue) { var t = q.Type.Value; query = query.Where(m => m.MovementType == t); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(m => m.TransactionDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(m => m.TransactionDate <= t); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(m => m.Material.Name.Contains(s) || m.Material.MaterialCode.Contains(s) ||
                                     (m.Reference != null && m.Reference.Contains(s)));
        }

        IOrderedQueryable<StockMovement> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("date", false) => query.OrderBy(m => m.TransactionDate),
            ("material", false) => query.OrderBy(m => m.Material.Name),
            ("material", true) => query.OrderByDescending(m => m.Material.Name),
            ("type", false) => query.OrderBy(m => m.MovementType),
            ("type", true) => query.OrderByDescending(m => m.MovementType),
            ("quantity", false) => query.OrderBy(m => m.Quantity),
            ("quantity", true) => query.OrderByDescending(m => m.Quantity),
            _ => query.OrderByDescending(m => m.TransactionDate)
        };

        return await ToDtos(ordered.ThenByDescending(m => m.Id)).ToPagedAsync(q, ct);
    }

    public Task<StockMovementDto?> GetMovementDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(m => m.Id == id)).FirstOrDefaultAsync(ct);

    public Task<StockMovement?> GetMovementEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<StockMovementDto?> GetByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct) =>
        ToDtos(_db.StockMovements.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && m.CreatedBy == userId && m.IdempotencyKey == key))
            .FirstOrDefaultAsync(ct);

    public Task<List<long>> ListIdsAsync(IQueryable<long> ids, CancellationToken ct) => ids.ToListAsync(ct);

    // ---------- what the posting rules need ----------

    public Task<MaterialInfo?> GetMaterialAsync(long orgId, long id, CancellationToken ct) =>
        _db.Materials.AsNoTracking()
            .Where(m => m.OrganizationId == orgId && m.Id == id)
            .Select(m => new MaterialInfo(m.Id, m.MaterialCode, m.Name, m.UnitId, m.Unit.Code, (int)m.Unit.DecimalPlaces, m.StandardUnitCost, m.IsActive))
            .FirstOrDefaultAsync(ct);

    public Task<Dictionary<long, LocationInfo>> GetLocationsAsync(long orgId, IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        var list = ids.ToList();
        return _db.InventoryLocations.AsNoTracking()
            .Where(l => l.OrganizationId == orgId && list.Contains(l.Id))
            .Select(l => new LocationInfo(l.Id, l.Name, l.LocationType, l.ProjectId, l.IsActive))
            .ToDictionaryAsync(l => l.Id, ct);
    }

    public Task<StockBalance?> GetBalanceAsync(long materialId, long locationId, CancellationToken ct) =>
        _db.StockBalances.FirstOrDefaultAsync(b => b.MaterialId == materialId && b.LocationId == locationId, ct);

    public async Task<decimal> BalanceQuantityAsync(long materialId, long locationId, CancellationToken ct) =>
        await _db.StockBalances.AsNoTracking()
            .Where(b => b.MaterialId == materialId && b.LocationId == locationId)
            .Select(b => (decimal?)b.QuantityOnHand)
            .FirstOrDefaultAsync(ct) ?? 0m;

    public Task<bool> IsReversedAsync(long movementId, CancellationToken ct) =>
        _db.StockMovements.AnyAsync(m => m.ReversesMovementId == movementId, ct);

    // ---------- writes ----------

    public void AddBalance(StockBalance balance) => _db.StockBalances.Add(balance);
    public void AddMovement(StockMovement movement) => _db.StockMovements.Add(movement);

    // The balances, the movement and the audit rows share one DbContext, so this saves them as one unit.
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}