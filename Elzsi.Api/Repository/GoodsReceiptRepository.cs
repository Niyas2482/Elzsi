using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class GoodsReceiptRepository : IGoodsReceiptRepository
{
    private readonly AppDbContext _db;

    public GoodsReceiptRepository(AppDbContext db) => _db = db;

    private IQueryable<GoodsReceipt> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.GoodsReceipts.Where(g => g.OrganizationId == scope.OrganizationId && ids.Contains(g.ProjectId));
    }

    private IQueryable<GoodsReceiptDto> ToDtos(IQueryable<GoodsReceipt> query) =>
        query.Select(g => new GoodsReceiptDto
        {
            Id = g.Id,
            GrnNumber = g.GrnNumber,
            PurchaseOrderId = g.PurchaseOrderId,
            PoNumber = g.PurchaseOrder.PoNumber,
            PoStatus = g.PurchaseOrder.Status,
            SupplierName = g.PurchaseOrder.Supplier.Name,
            ProjectId = g.ProjectId,
            ProjectCode = g.Project.ProjectCode,
            ProjectName = g.Project.ProjectName,
            ProjectCompleted = g.Project.Status == ProjectStatus.Completed,
            LocationId = g.LocationId,
            LocationName = g.Location.Name,
            ReceiptDate = g.ReceiptDate,
            DeliveryNoteNumber = g.DeliveryNoteNumber,
            Notes = g.Notes,
            Status = g.Status,
            CancelledByName = g.CancelledBy == null ? null
                : _db.Users.Where(u => u.Id == g.CancelledBy).Select(u => u.FullName).FirstOrDefault(),
            CancelledAt = g.CancelledAt,
            CancelReason = g.CancelReason,
            ReceivedById = g.CreatedBy,
            ReceivedByName = _db.Users.Where(u => u.Id == g.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = g.CreatedAt,
            LineCount = g.Lines.Count,
            RejectedLines = g.Lines.Count(l => l.RejectedQuantity > 0)
        });

    public async Task<PagedResult<GoodsReceiptDto>> SearchAsync(DataScope scope, GoodsReceiptListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(g => g.ProjectId == id); }
        if (q.PurchaseOrderId.HasValue) { var id = q.PurchaseOrderId.Value; query = query.Where(g => g.PurchaseOrderId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(g => g.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(g => g.ReceiptDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(g => g.ReceiptDate <= t); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(g => g.GrnNumber.Contains(s) || g.PurchaseOrder.PoNumber.Contains(s) ||
                                     g.PurchaseOrder.Supplier.Name.Contains(s) ||
                                     (g.DeliveryNoteNumber != null && g.DeliveryNoteNumber.Contains(s)));
        }

        IOrderedQueryable<GoodsReceipt> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("number", false) => query.OrderBy(g => g.GrnNumber),
            ("number", true) => query.OrderByDescending(g => g.GrnNumber),
            ("project", false) => query.OrderBy(g => g.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(g => g.Project.ProjectCode),
            ("status", false) => query.OrderBy(g => g.Status),
            ("status", true) => query.OrderByDescending(g => g.Status),
            ("date", false) => query.OrderBy(g => g.ReceiptDate),
            _ => query.OrderByDescending(g => g.ReceiptDate)
        };

        return await ToDtos(ordered.ThenByDescending(g => g.Id)).ToPagedAsync(q, ct);
    }

    public async Task<GoodsReceiptDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var dto = await ToDtos(Scoped(scope).AsNoTracking().Where(g => g.Id == id)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;

        dto.Lines = await _db.GoodsReceiptLines.AsNoTracking()
            .Where(l => l.GoodsReceiptId == id)
            .OrderBy(l => l.Id)
            .Select(l => new GoodsReceiptLineDto
            {
                Id = l.Id,
                PurchaseOrderLineId = l.PurchaseOrderLineId,
                MaterialId = l.MaterialId,
                MaterialCode = l.Material.MaterialCode,
                MaterialName = l.Material.Name,
                UnitCode = l.Unit.Code,
                AcceptedQuantity = l.AcceptedQuantity,
                RejectedQuantity = l.RejectedQuantity,
                RejectionReason = l.RejectionReason,
                StockMovementId = l.StockMovementId
            })
            .ToListAsync(ct);
        return dto;
    }

    public Task<GoodsReceipt?> GetEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct)
    {
        var query = Scoped(scope);
        if (withLines) query = query.Include(g => g.Lines);
        return query.FirstOrDefaultAsync(g => g.Id == id, ct);
    }

    public async Task<long?> FindByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct) =>
        await _db.GoodsReceipts.AsNoTracking()
            .Where(g => g.OrganizationId == orgId && g.CreatedBy == userId && g.IdempotencyKey == key)
            .Select(g => (long?)g.Id)
            .FirstOrDefaultAsync(ct);

    public Task<Dictionary<long, StockMovement>> GetMovementsAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        var list = ids.ToList();
        return _db.StockMovements.AsNoTracking().Include(m => m.Material)
            .Where(m => list.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
    }

    public void Add(GoodsReceipt receipt) => _db.GoodsReceipts.Add(receipt);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}