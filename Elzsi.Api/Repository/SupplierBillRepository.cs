using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class SupplierBillRepository : ISupplierBillRepository
{
    private readonly AppDbContext _db;

    public SupplierBillRepository(AppDbContext db) => _db = db;

    // A bill belongs to a project (through its order), so the project scope decides what each user sees.
    private IQueryable<SupplierBill> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.SupplierBills.Where(b => b.OrganizationId == scope.OrganizationId && ids.Contains(b.ProjectId));
    }

    private IQueryable<SupplierPayment> ScopedPayments(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.SupplierPayments.Where(p => p.OrganizationId == scope.OrganizationId && ids.Contains(p.SupplierBill.ProjectId));
    }

    private IQueryable<SupplierBillDto> ToDtos(IQueryable<SupplierBill> query) =>
        query.Select(b => new SupplierBillDto
        {
            Id = b.Id,
            BillNumber = b.BillNumber,
            SupplierInvoiceNumber = b.SupplierInvoiceNumber,
            PurchaseOrderId = b.PurchaseOrderId,
            PoNumber = b.PurchaseOrder.PoNumber,
            ProjectId = b.ProjectId,
            ProjectCode = b.Project.ProjectCode,
            ProjectName = b.Project.ProjectName,
            SupplierId = b.SupplierId,
            SupplierName = b.Supplier.Name,
            BillDate = b.BillDate,
            DueDate = b.DueDate,
            Notes = b.Notes,
            Status = b.Status,
            SubTotal = b.SubTotal,
            TaxTotal = b.TaxTotal,
            GrandTotal = b.GrandTotal,
            PaidAmount = b.PaidAmount,
            LineCount = b.Lines.Count,
            PostedAt = b.PostedAt,
            CancelledByName = b.CancelledBy == null ? null
                : _db.Users.Where(u => u.Id == b.CancelledBy).Select(u => u.FullName).FirstOrDefault(),
            CancelledAt = b.CancelledAt,
            CancelReason = b.CancelReason,
            CreatedById = b.CreatedBy,
            CreatedByName = _db.Users.Where(u => u.Id == b.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = b.CreatedAt,
            RowVersion = b.RowVersion
        });

    private IQueryable<SupplierPaymentDto> ToPaymentDtos(IQueryable<SupplierPayment> query) =>
        query.Select(p => new SupplierPaymentDto
        {
            Id = p.Id,
            PaymentNumber = p.PaymentNumber,
            SupplierBillId = p.SupplierBillId,
            BillNumber = p.SupplierBill.BillNumber,
            SupplierInvoiceNumber = p.SupplierBill.SupplierInvoiceNumber,
            SupplierId = p.SupplierBill.SupplierId,
            SupplierName = p.SupplierBill.Supplier.Name,
            ProjectCode = p.SupplierBill.Project.ProjectCode,
            PaymentDate = p.PaymentDate,
            Amount = p.Amount,
            Mode = p.PaymentMode,
            ReferenceNumber = p.ReferenceNumber,
            Notes = p.Notes,
            Status = p.Status,
            CancelledByName = p.CancelledBy == null ? null
                : _db.Users.Where(u => u.Id == p.CancelledBy).Select(u => u.FullName).FirstOrDefault(),
            CancelledAt = p.CancelledAt,
            CancelReason = p.CancelReason,
            PaidByName = _db.Users.Where(u => u.Id == p.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = p.CreatedAt
        });

    // ---------- bills ----------

    public async Task<PagedResult<SupplierBillDto>> SearchBillsAsync(DataScope scope, SupplierBillListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        if (q.SupplierId.HasValue) { var id = q.SupplierId.Value; query = query.Where(b => b.SupplierId == id); }
        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(b => b.ProjectId == id); }
        if (q.PurchaseOrderId.HasValue) { var id = q.PurchaseOrderId.Value; query = query.Where(b => b.PurchaseOrderId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(b => b.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(b => b.BillDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(b => b.BillDate <= t); }

        if (q.Overdue == true)
        {
            var today = IndiaTime.Today;
            query = query.Where(b => b.DueDate < today && (b.Status == SupplierBillStatus.Posted || b.Status == SupplierBillStatus.PartiallyPaid));
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(b => b.BillNumber.Contains(s) || b.SupplierInvoiceNumber.Contains(s) ||
                                     b.Supplier.Name.Contains(s) || b.PurchaseOrder.PoNumber.Contains(s) ||
                                     b.Project.ProjectCode.Contains(s));
        }

        IOrderedQueryable<SupplierBill> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("number", false) => query.OrderBy(b => b.BillNumber),
            ("number", true) => query.OrderByDescending(b => b.BillNumber),
            ("due", false) => query.OrderBy(b => b.DueDate),
            ("due", true) => query.OrderByDescending(b => b.DueDate),
            ("supplier", false) => query.OrderBy(b => b.Supplier.Name),
            ("supplier", true) => query.OrderByDescending(b => b.Supplier.Name),
            ("amount", false) => query.OrderBy(b => b.GrandTotal),
            ("amount", true) => query.OrderByDescending(b => b.GrandTotal),
            ("status", false) => query.OrderBy(b => b.Status),
            ("status", true) => query.OrderByDescending(b => b.Status),
            ("date", false) => query.OrderBy(b => b.BillDate),
            _ => query.OrderByDescending(b => b.BillDate)
        };

        return await ToDtos(ordered.ThenByDescending(b => b.Id)).ToPagedAsync(q, ct);
    }

    public async Task<SupplierBillDto?> GetBillDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var dto = await ToDtos(Scoped(scope).AsNoTracking().Where(b => b.Id == id)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;

        dto.Lines = await _db.SupplierBillLines.AsNoTracking()
            .Where(l => l.SupplierBillId == id)
            .OrderBy(l => l.Id)
            .Select(l => new SupplierBillLineDto
            {
                Id = l.Id,
                PurchaseOrderLineId = l.PurchaseOrderLineId,
                MaterialId = l.MaterialId,
                MaterialCode = l.Material.MaterialCode,
                MaterialName = l.Material.Name,
                UnitCode = l.Unit.Code,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                OrderPrice = l.PurchaseOrderLine.UnitPrice,
                TaxPercent = l.TaxPercent,
                LineAmount = l.LineAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal
            })
            .ToListAsync(ct);
        return dto;
    }

    public Task<SupplierBill?> GetBillEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct)
    {
        var query = Scoped(scope);
        if (withLines) query = query.Include(b => b.Lines);
        return query.FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    public Task<bool> InvoiceExistsAsync(long orgId, long supplierId, string invoiceNumber, long? excludeBillId, CancellationToken ct) =>
        _db.SupplierBills.AnyAsync(b => b.OrganizationId == orgId && b.SupplierId == supplierId
                                        && b.SupplierInvoiceNumber == invoiceNumber && b.Status != SupplierBillStatus.Cancelled
                                        && (excludeBillId == null || b.Id != excludeBillId), ct);

    public async Task<Dictionary<long, decimal>> BilledQuantitiesAsync(IReadOnlyCollection<long> orderLineIds, long? excludeBillId, CancellationToken ct)
    {
        var list = orderLineIds.ToList();
        var rows = await _db.SupplierBillLines.AsNoTracking()
            .Where(l => list.Contains(l.PurchaseOrderLineId)
                        && l.SupplierBill.Status != SupplierBillStatus.Cancelled
                        && (excludeBillId == null || l.SupplierBillId != excludeBillId))
            .Select(l => new { l.PurchaseOrderLineId, l.Quantity })
            .ToListAsync(ct);

        return rows.GroupBy(r => r.PurchaseOrderLineId).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));
    }

    public async Task<List<PayableRowDto>> PayablesAsync(DataScope scope, CancellationToken ct)
    {
        var today = IndiaTime.Today;
        return await Scoped(scope).AsNoTracking()
            .Where(b => b.Status == SupplierBillStatus.Posted || b.Status == SupplierBillStatus.PartiallyPaid)
            .GroupBy(b => new { b.SupplierId, b.Supplier.Name })
            .Select(g => new PayableRowDto
            {
                SupplierId = g.Key.SupplierId,
                SupplierName = g.Key.Name,
                OpenBills = g.Count(),
                Outstanding = g.Sum(b => b.GrandTotal - b.PaidAmount),
                Overdue = g.Sum(b => b.DueDate < today ? b.GrandTotal - b.PaidAmount : 0m)
            })
            .OrderByDescending(r => r.Outstanding)
            .ToListAsync(ct);
    }

    // ---------- payments ----------

    public Task<List<SupplierPaymentDto>> PaymentsOfBillAsync(long billId, CancellationToken ct) =>
        ToPaymentDtos(_db.SupplierPayments.AsNoTracking().Where(p => p.SupplierBillId == billId))
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .ToListAsync(ct);

    public async Task<PagedResult<SupplierPaymentDto>> SearchPaymentsAsync(DataScope scope, SupplierPaymentListQuery q, CancellationToken ct)
    {
        var query = ScopedPayments(scope).AsNoTracking();

        if (q.SupplierId.HasValue) { var id = q.SupplierId.Value; query = query.Where(p => p.SupplierBill.SupplierId == id); }
        if (q.BillId.HasValue) { var id = q.BillId.Value; query = query.Where(p => p.SupplierBillId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(p => p.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(p => p.PaymentDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(p => p.PaymentDate <= t); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(p => p.PaymentNumber.Contains(s) || p.SupplierBill.BillNumber.Contains(s) ||
                                     p.SupplierBill.Supplier.Name.Contains(s) ||
                                     (p.ReferenceNumber != null && p.ReferenceNumber.Contains(s)));
        }

        IOrderedQueryable<SupplierPayment> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("number", false) => query.OrderBy(p => p.PaymentNumber),
            ("number", true) => query.OrderByDescending(p => p.PaymentNumber),
            ("amount", false) => query.OrderBy(p => p.Amount),
            ("amount", true) => query.OrderByDescending(p => p.Amount),
            ("supplier", false) => query.OrderBy(p => p.SupplierBill.Supplier.Name),
            ("supplier", true) => query.OrderByDescending(p => p.SupplierBill.Supplier.Name),
            ("date", false) => query.OrderBy(p => p.PaymentDate),
            _ => query.OrderByDescending(p => p.PaymentDate)
        };

        return await ToPaymentDtos(ordered.ThenByDescending(p => p.Id)).ToPagedAsync(q, ct);
    }

    public Task<SupplierPaymentDto?> GetPaymentDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToPaymentDtos(ScopedPayments(scope).AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct);

    public Task<SupplierPayment?> GetPaymentEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        ScopedPayments(scope).FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<long?> FindPaymentByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct) =>
        await _db.SupplierPayments.AsNoTracking()
            .Where(p => p.OrganizationId == orgId && p.CreatedBy == userId && p.IdempotencyKey == key)
            .Select(p => (long?)p.Id)
            .FirstOrDefaultAsync(ct);

    // ---------- writes ----------

    public void AddBill(SupplierBill bill) => _db.SupplierBills.Add(bill);

    public void RemoveBill(SupplierBill bill)
    {
        _db.SupplierBillLines.RemoveRange(bill.Lines);
        _db.SupplierBills.Remove(bill);
    }

    public void RemoveBillLine(SupplierBillLine line) => _db.SupplierBillLines.Remove(line);
    public void AddPayment(SupplierPayment payment) => _db.SupplierPayments.Add(payment);

    public void SetOriginalRowVersion(SupplierBill bill, byte[] rowVersion) =>
        _db.Entry(bill).Property(b => b.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}