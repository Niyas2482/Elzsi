using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class ProcurementRepository : IProcurementRepository
{
    private readonly AppDbContext _db;

    public ProcurementRepository(AppDbContext db) => _db = db;

    // =============== purchase requests ===============

    // A request belongs to a project, so the project scope decides what each user sees.
    private IQueryable<PurchaseRequest> ScopedRequests(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.PurchaseRequests.Where(r => r.OrganizationId == scope.OrganizationId && ids.Contains(r.ProjectId));
    }

    private IQueryable<PurchaseRequestDto> ToRequestDtos(IQueryable<PurchaseRequest> query) =>
        query.Select(r => new PurchaseRequestDto
        {
            Id = r.Id,
            PrNumber = r.PrNumber,
            ProjectId = r.ProjectId,
            ProjectCode = r.Project.ProjectCode,
            ProjectName = r.Project.ProjectName,
            ProjectCompleted = r.Project.Status == ProjectStatus.Completed,
            RequiredByDate = r.RequiredByDate,
            Priority = r.Priority,
            Notes = r.Notes,
            Status = r.Status,
            SubmittedAt = r.SubmittedAt,
            DecidedByName = r.DecidedBy == null ? null
                : _db.Users.Where(u => u.Id == r.DecidedBy).Select(u => u.FullName).FirstOrDefault(),
            DecidedAt = r.DecidedAt,
            DecisionNote = r.DecisionNote,
            CreatedById = r.CreatedBy,
            CreatedByName = _db.Users.Where(u => u.Id == r.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = r.CreatedAt,
            LineCount = r.Lines.Count,
            QuotationCount = _db.Quotations.Count(q => q.PurchaseRequestId == r.Id),
            RowVersion = r.RowVersion
        });

    public async Task<PagedResult<PurchaseRequestDto>> SearchRequestsAsync(DataScope scope, PurchaseRequestListQuery q, CancellationToken ct)
    {
        var userId = scope.UserId;
        var query = ScopedRequests(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(r => r.ProjectId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(r => r.Status == s); }
        if (q.Mine == true) query = query.Where(r => r.CreatedBy == userId);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(r => r.PrNumber.Contains(s) || r.Project.ProjectCode.Contains(s) ||
                                     (r.Notes != null && r.Notes.Contains(s)) ||
                                     r.Lines.Any(l => l.Material.Name.Contains(s)));
        }

        IOrderedQueryable<PurchaseRequest> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("required", false) => query.OrderBy(r => r.RequiredByDate),
            ("required", true) => query.OrderByDescending(r => r.RequiredByDate),
            ("number", false) => query.OrderBy(r => r.PrNumber),
            ("number", true) => query.OrderByDescending(r => r.PrNumber),
            ("project", false) => query.OrderBy(r => r.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(r => r.Project.ProjectCode),
            ("status", false) => query.OrderBy(r => r.Status),
            ("status", true) => query.OrderByDescending(r => r.Status),
            ("created", false) => query.OrderBy(r => r.CreatedAt),
            _ => query.OrderByDescending(r => r.CreatedAt)
        };

        return await ToRequestDtos(ordered.ThenBy(r => r.Id)).ToPagedAsync(q, ct);
    }

    public async Task<PurchaseRequestDto?> GetRequestDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var dto = await ToRequestDtos(ScopedRequests(scope).AsNoTracking().Where(r => r.Id == id)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;

        dto.Lines = await _db.PurchaseRequestLines.AsNoTracking()
            .Where(l => l.PurchaseRequestId == id)
            .OrderBy(l => l.Id)
            .Select(l => new PurchaseRequestLineDto
            {
                Id = l.Id,
                MaterialId = l.MaterialId,
                MaterialCode = l.Material.MaterialCode,
                MaterialName = l.Material.Name,
                UnitCode = l.Unit.Code,
                UnitDecimals = l.Unit.DecimalPlaces,
                Quantity = l.Quantity,
                Note = l.Note
            })
            .ToListAsync(ct);
        return dto;
    }

    public Task<PurchaseRequest?> GetRequestEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct)
    {
        var query = ScopedRequests(scope);
        if (withLines) query = query.Include(r => r.Lines);
        return query.FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public Task<Dictionary<long, MaterialUnitInfo>> GetMaterialsAsync(long orgId, IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        var list = ids.ToList();
        return _db.Materials.AsNoTracking()
            .Where(m => m.OrganizationId == orgId && list.Contains(m.Id))
            .Select(m => new MaterialUnitInfo(m.Id, m.MaterialCode, m.Name, m.UnitId, m.Unit.Code, (int)m.Unit.DecimalPlaces, m.IsActive))
            .ToDictionaryAsync(m => m.Id, ct);
    }

    public void AddRequest(PurchaseRequest request) => _db.PurchaseRequests.Add(request);

    public void RemoveRequest(PurchaseRequest request)
    {
        _db.PurchaseRequestLines.RemoveRange(request.Lines);
        _db.PurchaseRequests.Remove(request);
    }

    public void RemoveRequestLine(PurchaseRequestLine line) => _db.PurchaseRequestLines.Remove(line);

    public void SetOriginalRowVersion(PurchaseRequest request, byte[] rowVersion) =>
        _db.Entry(request).Property(r => r.RowVersion).OriginalValue = rowVersion;

    // =============== quotations ===============

    private IQueryable<Quotation> ScopedQuotations(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.Quotations.Where(q => q.OrganizationId == scope.OrganizationId && ids.Contains(q.PurchaseRequest.ProjectId));
    }

    private IQueryable<QuotationDto> ToQuotationDtos(IQueryable<Quotation> query) =>
        query.Select(q => new QuotationDto
        {
            Id = q.Id,
            QuotationNumber = q.QuotationNumber,
            PurchaseRequestId = q.PurchaseRequestId,
            PrNumber = q.PurchaseRequest.PrNumber,
            PrStatus = q.PurchaseRequest.Status,
            SupplierId = q.SupplierId,
            SupplierName = q.Supplier.Name,
            QuotationDate = q.QuotationDate,
            ValidUntil = q.ValidUntil,
            DeliveryDays = q.DeliveryDays,
            PaymentTermsDays = q.PaymentTermsDays,
            Notes = q.Notes,
            Status = q.Status,
            SubTotal = q.Lines.Sum(l => (decimal?)l.LineAmount) ?? 0m,
            TaxTotal = q.Lines.Sum(l => (decimal?)l.TaxAmount) ?? 0m,
            GrandTotal = q.Lines.Sum(l => (decimal?)l.LineTotal) ?? 0m,
            LinesQuoted = q.Lines.Count,
            TotalLines = _db.PurchaseRequestLines.Count(l => l.PurchaseRequestId == q.PurchaseRequestId),
            RowVersion = q.RowVersion
        });

    private async Task AttachLinesAsync(List<QuotationDto> items, CancellationToken ct)
    {
        if (items.Count == 0) return;
        var ids = items.Select(i => i.Id).ToList();

        var lines = await _db.QuotationLines.AsNoTracking()
            .Where(l => ids.Contains(l.QuotationId))
            .OrderBy(l => l.Id)
            .Select(l => new QuotationLineDto
            {
                Id = l.Id,
                QuotationId = l.QuotationId,
                PurchaseRequestLineId = l.PurchaseRequestLineId,
                MaterialId = l.MaterialId,
                MaterialCode = l.Material.MaterialCode,
                MaterialName = l.Material.Name,
                UnitCode = l.Material.Unit.Code,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                TaxPercent = l.TaxPercent,
                LineAmount = l.LineAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal
            })
            .ToListAsync(ct);

        var byQuote = lines.ToLookup(l => l.QuotationId);
        foreach (var item in items) item.Lines = byQuote[item.Id].ToList();
    }

    public async Task<List<QuotationDto>> QuotationsForRequestAsync(long requestId, DataScope scope, CancellationToken ct)
    {
        var items = await ToQuotationDtos(ScopedQuotations(scope).AsNoTracking()
                .Where(q => q.PurchaseRequestId == requestId).OrderBy(q => q.Id))
            .ToListAsync(ct);
        await AttachLinesAsync(items, ct);
        return items;
    }

    public async Task<QuotationDto?> GetQuotationDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var dto = await ToQuotationDtos(ScopedQuotations(scope).AsNoTracking().Where(q => q.Id == id)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;
        await AttachLinesAsync(new List<QuotationDto> { dto }, ct);
        return dto;
    }

    public Task<Quotation?> GetQuotationEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct)
    {
        var query = ScopedQuotations(scope);
        if (withLines) query = query.Include(q => q.Lines);
        return query.FirstOrDefaultAsync(q => q.Id == id, ct);
    }

    public Task<bool> QuotationExistsAsync(long requestId, long supplierId, long? excludeId, CancellationToken ct) =>
        _db.Quotations.AnyAsync(q => q.PurchaseRequestId == requestId && q.SupplierId == supplierId && (excludeId == null || q.Id != excludeId), ct);

    public Task<List<Quotation>> SelectedQuotationsAsync(long requestId, CancellationToken ct) =>
        _db.Quotations.Where(q => q.PurchaseRequestId == requestId && q.Status == QuotationStatus.Selected).ToListAsync(ct);

    public void AddQuotation(Quotation quotation) => _db.Quotations.Add(quotation);

    public void RemoveQuotation(Quotation quotation)
    {
        _db.QuotationLines.RemoveRange(quotation.Lines);
        _db.Quotations.Remove(quotation);
    }

    public void RemoveQuotationLine(QuotationLine line) => _db.QuotationLines.Remove(line);

    public void SetOriginalRowVersion(Quotation quotation, byte[] rowVersion) =>
        _db.Entry(quotation).Property(q => q.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}