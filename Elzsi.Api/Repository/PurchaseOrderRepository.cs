using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class PurchaseOrderRepository : IPurchaseOrderRepository
{
    private readonly AppDbContext _db;

    public PurchaseOrderRepository(AppDbContext db) => _db = db;

    // An order belongs to a project, so the project scope decides what each user sees.
    private IQueryable<PurchaseOrder> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.PurchaseOrders.Where(p => p.OrganizationId == scope.OrganizationId && ids.Contains(p.ProjectId));
    }

    private IQueryable<PurchaseOrderDto> ToDtos(IQueryable<PurchaseOrder> query) =>
        query.Select(p => new PurchaseOrderDto
        {
            Id = p.Id,
            PoNumber = p.PoNumber,
            PurchaseRequestId = p.PurchaseRequestId,
            PrNumber = p.PurchaseRequest.PrNumber,
            ProjectId = p.ProjectId,
            ProjectCode = p.Project.ProjectCode,
            ProjectName = p.Project.ProjectName,
            ProjectCompleted = p.Project.Status == ProjectStatus.Completed,
            SupplierId = p.SupplierId,
            SupplierName = p.Supplier.Name,
            QuotationId = p.QuotationId,
            QuotationNumber = p.Quotation != null ? p.Quotation.QuotationNumber : null,
            OrderDate = p.OrderDate,
            ExpectedDeliveryDate = p.ExpectedDeliveryDate,
            PaymentTermsDays = p.PaymentTermsDays,
            Notes = p.Notes,
            Status = p.Status,
            SubTotal = p.Lines.Sum(l => (decimal?)l.LineAmount) ?? 0m,
            TaxTotal = p.Lines.Sum(l => (decimal?)l.TaxAmount) ?? 0m,
            GrandTotal = p.Lines.Sum(l => (decimal?)l.LineTotal) ?? 0m,
            LineCount = p.Lines.Count,
            FullyReceivedLines = p.Lines.Count(l => l.AcceptedQuantity >= l.OrderedQuantity),
            ReceiptCount = _db.GoodsReceipts.Count(g => g.PurchaseOrderId == p.Id && g.Status == GoodsReceiptStatus.Posted),
            ApprovedByName = p.ApprovedBy == null ? null
                : _db.Users.Where(u => u.Id == p.ApprovedBy).Select(u => u.FullName).FirstOrDefault(),
            ApprovedAt = p.ApprovedAt,
            ClosedByName = p.ClosedBy == null ? null
                : _db.Users.Where(u => u.Id == p.ClosedBy).Select(u => u.FullName).FirstOrDefault(),
            ClosedAt = p.ClosedAt,
            ClosureNote = p.ClosureNote,
            CreatedById = p.CreatedBy,
            CreatedByName = _db.Users.Where(u => u.Id == p.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = p.CreatedAt,
            RowVersion = p.RowVersion
        });

    // ---------- reads ----------

    public async Task<PagedResult<PurchaseOrderDto>> SearchAsync(DataScope scope, PurchaseOrderListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(p => p.ProjectId == id); }
        if (q.SupplierId.HasValue) { var id = q.SupplierId.Value; query = query.Where(p => p.SupplierId == id); }
        if (q.PurchaseRequestId.HasValue) { var id = q.PurchaseRequestId.Value; query = query.Where(p => p.PurchaseRequestId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(p => p.Status == s); }

        if (q.Overdue == true)
        {
            var today = IndiaTime.Today;
            query = query.Where(p => p.ExpectedDeliveryDate != null && p.ExpectedDeliveryDate < today &&
                                     (p.Status == PurchaseOrderStatus.Approved || p.Status == PurchaseOrderStatus.PartiallyReceived));
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(p => p.PoNumber.Contains(s) || p.PurchaseRequest.PrNumber.Contains(s) ||
                                     p.Supplier.Name.Contains(s) || p.Project.ProjectCode.Contains(s));
        }

        IOrderedQueryable<PurchaseOrder> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("number", false) => query.OrderBy(p => p.PoNumber),
            ("number", true) => query.OrderByDescending(p => p.PoNumber),
            ("expected", false) => query.OrderBy(p => p.ExpectedDeliveryDate),
            ("expected", true) => query.OrderByDescending(p => p.ExpectedDeliveryDate),
            ("supplier", false) => query.OrderBy(p => p.Supplier.Name),
            ("supplier", true) => query.OrderByDescending(p => p.Supplier.Name),
            ("project", false) => query.OrderBy(p => p.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(p => p.Project.ProjectCode),
            ("status", false) => query.OrderBy(p => p.Status),
            ("status", true) => query.OrderByDescending(p => p.Status),
            ("date", false) => query.OrderBy(p => p.OrderDate),
            _ => query.OrderByDescending(p => p.OrderDate)
        };

        return await ToDtos(ordered.ThenByDescending(p => p.Id)).ToPagedAsync(q, ct);
    }

    public async Task<PurchaseOrderDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var dto = await ToDtos(Scoped(scope).AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;

        dto.Lines = await _db.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.PurchaseOrderId == id)
            .OrderBy(l => l.Id)
            .Select(l => new PurchaseOrderLineDto
            {
                Id = l.Id,
                PurchaseRequestLineId = l.PurchaseRequestLineId,
                MaterialId = l.MaterialId,
                MaterialCode = l.Material.MaterialCode,
                MaterialName = l.Material.Name,
                UnitCode = l.Unit.Code,
                UnitDecimals = l.Unit.DecimalPlaces,
                OrderedQuantity = l.OrderedQuantity,
                AcceptedQuantity = l.AcceptedQuantity,
                RejectedQuantity = l.RejectedQuantity,
                RemainingQuantity = l.OrderedQuantity - l.AcceptedQuantity,
                UnitPrice = l.UnitPrice,
                TaxPercent = l.TaxPercent,
                LineAmount = l.LineAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal
            })
            .ToListAsync(ct);
        return dto;
    }

    public Task<PurchaseOrder?> GetEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct)
    {
        var query = Scoped(scope);
        if (withLines) query = query.Include(p => p.Lines);
        return query.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    // ---------- what the ordering rules need ----------

    public async Task<Dictionary<long, decimal>> CommittedAsync(long requestId, long? excludeOrderId, CancellationToken ct)
    {
        var rows = await _db.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.PurchaseOrder.PurchaseRequestId == requestId
                        && l.PurchaseOrder.Status != PurchaseOrderStatus.Cancelled
                        && (excludeOrderId == null || l.PurchaseOrderId != excludeOrderId))
            .Select(l => new
            {
                l.PurchaseRequestLineId,
                Qty = l.PurchaseOrder.Status == PurchaseOrderStatus.Closed ? l.AcceptedQuantity : l.OrderedQuantity
            })
            .ToListAsync(ct);

        return rows.GroupBy(r => r.PurchaseRequestLineId).ToDictionary(g => g.Key, g => g.Sum(r => r.Qty));
    }

    public Task<int> ActiveOrderCountAsync(long requestId, long? excludeOrderId, CancellationToken ct) =>
        _db.PurchaseOrders.CountAsync(p => p.PurchaseRequestId == requestId
                                           && p.Status != PurchaseOrderStatus.Cancelled
                                           && (excludeOrderId == null || p.Id != excludeOrderId), ct);

    public Task<int> PostedReceiptCountAsync(long orderId, CancellationToken ct) =>
        _db.GoodsReceipts.CountAsync(g => g.PurchaseOrderId == orderId && g.Status == GoodsReceiptStatus.Posted, ct);

    // ---------- writes ----------

    public void Add(PurchaseOrder order) => _db.PurchaseOrders.Add(order);

    public void Remove(PurchaseOrder order)
    {
        _db.PurchaseOrderLines.RemoveRange(order.Lines);
        _db.PurchaseOrders.Remove(order);
    }

    public void RemoveLine(PurchaseOrderLine line) => _db.PurchaseOrderLines.Remove(line);

    public void SetOriginalRowVersion(PurchaseOrder order, byte[] rowVersion) =>
        _db.Entry(order).Property(p => p.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}