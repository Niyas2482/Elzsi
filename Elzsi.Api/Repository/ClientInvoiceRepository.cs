using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class ClientInvoiceRepository : IClientInvoiceRepository
{
    private readonly AppDbContext _db;

    public ClientInvoiceRepository(AppDbContext db) => _db = db;

    private IQueryable<ClientInvoice> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.ClientInvoices.Where(i => i.OrganizationId == scope.OrganizationId && ids.Contains(i.ProjectId));
    }

    private IQueryable<ClientInvoiceDto> ToDtos(IQueryable<ClientInvoice> query) =>
        query.Select(i => new ClientInvoiceDto
        {
            Id = i.Id,
            InvoiceNumber = i.InvoiceNumber,
            ClientReferenceNumber = i.ClientReferenceNumber,
            ProjectId = i.ProjectId,
            ProjectCode = i.Project.ProjectCode,
            ProjectName = i.Project.ProjectName,
            ClientId = i.ClientId,
            ClientName = i.Client.Name,
            InvoiceDate = i.InvoiceDate,
            DueDate = i.DueDate,
            Description = i.Description,
            Notes = i.Notes,
            Amount = i.Amount,
            TaxPercent = i.TaxPercent,
            TaxAmount = i.TaxAmount,
            TotalAmount = i.TotalAmount,
            ReceivedAmount = i.ReceivedAmount,
            Status = i.Status,
            PostedAt = i.PostedAt,
            CancelledByName = i.CancelledBy == null ? null
                : _db.Users.Where(u => u.Id == i.CancelledBy).Select(u => u.FullName).FirstOrDefault(),
            CancelledAt = i.CancelledAt,
            CancelReason = i.CancelReason,
            CreatedById = i.CreatedBy,
            CreatedByName = _db.Users.Where(u => u.Id == i.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = i.CreatedAt,
            RowVersion = i.RowVersion
        });

    private IQueryable<ClientReceiptDto> ToReceiptDtos(IQueryable<ClientReceipt> query) =>
        query.Select(r => new ClientReceiptDto
        {
            Id = r.Id,
            ReceiptNumber = r.ReceiptNumber,
            ClientInvoiceId = r.ClientInvoiceId,
            InvoiceNumber = r.ClientInvoice.InvoiceNumber,
            ClientId = r.ClientInvoice.ClientId,
            ClientName = r.ClientInvoice.Client.Name,
            ProjectCode = r.ClientInvoice.Project.ProjectCode,
            ReceiptDate = r.ReceiptDate,
            Amount = r.Amount,
            PaymentMode = r.PaymentMode,
            ReferenceNumber = r.ReferenceNumber,
            Notes = r.Notes,
            Status = r.Status,
            CancelledByName = r.CancelledBy == null ? null
                : _db.Users.Where(u => u.Id == r.CancelledBy).Select(u => u.FullName).FirstOrDefault(),
            CancelledAt = r.CancelledAt,
            CancelReason = r.CancelReason,
            ReceivedByName = _db.Users.Where(u => u.Id == r.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = r.CreatedAt
        });

    // ---------- invoices ----------

    public async Task<PagedResult<ClientInvoiceDto>> SearchAsync(DataScope scope, ClientInvoiceListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(i => i.ProjectId == id); }
        if (q.ClientId.HasValue) { var id = q.ClientId.Value; query = query.Where(i => i.ClientId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(i => i.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(i => i.InvoiceDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(i => i.InvoiceDate <= t); }

        if (q.Overdue == true)
        {
            var today = IndiaTime.Today;
            query = query.Where(i => i.DueDate < today &&
                                     (i.Status == ClientInvoiceStatus.Posted || i.Status == ClientInvoiceStatus.PartiallyReceived));
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(i => i.InvoiceNumber.Contains(s) || i.Client.Name.Contains(s) ||
                                     i.Project.ProjectCode.Contains(s) || i.Description.Contains(s) ||
                                     (i.ClientReferenceNumber != null && i.ClientReferenceNumber.Contains(s)));
        }

        IOrderedQueryable<ClientInvoice> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("due", false) => query.OrderBy(i => i.DueDate),
            ("due", true) => query.OrderByDescending(i => i.DueDate),
            ("amount", false) => query.OrderBy(i => i.TotalAmount),
            ("amount", true) => query.OrderByDescending(i => i.TotalAmount),
            ("client", false) => query.OrderBy(i => i.Client.Name),
            ("client", true) => query.OrderByDescending(i => i.Client.Name),
            ("status", false) => query.OrderBy(i => i.Status),
            ("status", true) => query.OrderByDescending(i => i.Status),
            ("date", false) => query.OrderBy(i => i.InvoiceDate),
            _ => query.OrderByDescending(i => i.InvoiceDate)
        };

        return await ToDtos(ordered.ThenByDescending(i => i.Id)).ToPagedAsync(q, ct);
    }

    public async Task<ClientInvoiceDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var dto = await ToDtos(Scoped(scope).AsNoTracking().Where(i => i.Id == id)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;
        dto.Receipts = await ReceiptsOfInvoiceAsync(id, ct);
        return dto;
    }

    public Task<ClientInvoice?> GetEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task<decimal> InvoicedTotalAsync(long projectId, long? excludeId, CancellationToken ct) =>
        await _db.ClientInvoices.AsNoTracking()
            .Where(i => i.ProjectId == projectId && i.Status != ClientInvoiceStatus.Cancelled
                        && (excludeId == null || i.Id != excludeId))
            .SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0m;

    public async Task<List<ReceivableRowDto>> ReceivablesAsync(DataScope scope, CancellationToken ct)
    {
        var today = IndiaTime.Today;
        return await Scoped(scope).AsNoTracking()
            .Where(i => i.Status == ClientInvoiceStatus.Posted || i.Status == ClientInvoiceStatus.PartiallyReceived)
            .GroupBy(i => new { i.ClientId, i.Client.Name })
            .Select(g => new ReceivableRowDto
            {
                ClientId = g.Key.ClientId,
                ClientName = g.Key.Name,
                OpenInvoices = g.Count(),
                Outstanding = g.Sum(i => i.TotalAmount - i.ReceivedAmount),
                Overdue = g.Sum(i => i.DueDate < today ? i.TotalAmount - i.ReceivedAmount : 0m)
            })
            .OrderByDescending(r => r.Outstanding)
            .ToListAsync(ct);
    }

    public async Task<ProjectInvoicingSummaryDto> ProjectSummaryAsync(long projectId, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().Where(p => p.Id == projectId).Select(p => new { p.ApprovedBudget }).FirstOrDefaultAsync(ct);
        var invoiced = await _db.ClientInvoices.AsNoTracking()
            .Where(i => i.ProjectId == projectId && i.Status != ClientInvoiceStatus.Cancelled)
            .SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0m;
        var received = await _db.ClientInvoices.AsNoTracking()
            .Where(i => i.ProjectId == projectId && i.Status != ClientInvoiceStatus.Cancelled)
            .SumAsync(i => (decimal?)i.ReceivedAmount, ct) ?? 0m;
        var budget = project?.ApprovedBudget ?? 0m;
        return new ProjectInvoicingSummaryDto
        {
            ProjectId = projectId,
            ApprovedBudget = budget,
            TotalInvoiced = invoiced,
            TotalReceived = received,
            Remaining = budget - invoiced
        };
    }

    // ---------- receipts ----------

    public async Task<PagedResult<ClientReceiptDto>> SearchReceiptsAsync(DataScope scope, ClientReceiptListQuery q, CancellationToken ct)
    {
        var ids = scope.ProjectIds;
        var query = _db.ClientReceipts.AsNoTracking()
            .Where(r => r.OrganizationId == scope.OrganizationId && ids.Contains(r.ClientInvoice.ProjectId));

        if (q.ClientId.HasValue) { var id = q.ClientId.Value; query = query.Where(r => r.ClientInvoice.ClientId == id); }
        if (q.InvoiceId.HasValue) { var id = q.InvoiceId.Value; query = query.Where(r => r.ClientInvoiceId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(r => r.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(r => r.ReceiptDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(r => r.ReceiptDate <= t); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(r => r.ReceiptNumber.Contains(s) || r.ClientInvoice.InvoiceNumber.Contains(s) ||
                                     r.ClientInvoice.Client.Name.Contains(s) ||
                                     (r.ReferenceNumber != null && r.ReferenceNumber.Contains(s)));
        }

        IOrderedQueryable<ClientReceipt> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("amount", false) => query.OrderBy(r => r.Amount),
            ("amount", true) => query.OrderByDescending(r => r.Amount),
            ("client", false) => query.OrderBy(r => r.ClientInvoice.Client.Name),
            ("client", true) => query.OrderByDescending(r => r.ClientInvoice.Client.Name),
            ("date", false) => query.OrderBy(r => r.ReceiptDate),
            _ => query.OrderByDescending(r => r.ReceiptDate)
        };

        return await ToReceiptDtos(ordered.ThenByDescending(r => r.Id)).ToPagedAsync(q, ct);
    }

    public Task<ClientReceiptDto?> GetReceiptDtoAsync(long id, DataScope scope, CancellationToken ct)
    {
        var ids = scope.ProjectIds;
        return ToReceiptDtos(_db.ClientReceipts.AsNoTracking()
            .Where(r => r.OrganizationId == scope.OrganizationId && ids.Contains(r.ClientInvoice.ProjectId) && r.Id == id))
            .FirstOrDefaultAsync(ct);
    }

    public Task<ClientReceipt?> GetReceiptEntityAsync(long id, DataScope scope, CancellationToken ct)
    {
        var ids = scope.ProjectIds;
        return _db.ClientReceipts.FirstOrDefaultAsync(r => r.OrganizationId == scope.OrganizationId
                                                            && ids.Contains(r.ClientInvoice.ProjectId) && r.Id == id, ct);
    }

    public async Task<long?> FindByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct) =>
        await _db.ClientReceipts.AsNoTracking()
            .Where(r => r.OrganizationId == orgId && r.CreatedBy == userId && r.IdempotencyKey == key)
            .Select(r => (long?)r.Id)
            .FirstOrDefaultAsync(ct);

    public Task<List<ClientReceiptDto>> ReceiptsOfInvoiceAsync(long invoiceId, CancellationToken ct) =>
        ToReceiptDtos(_db.ClientReceipts.AsNoTracking().Where(r => r.ClientInvoiceId == invoiceId))
            .OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .ToListAsync(ct);

    // ---------- writes ----------

    public void Add(ClientInvoice invoice) => _db.ClientInvoices.Add(invoice);
    public void Remove(ClientInvoice invoice) => _db.ClientInvoices.Remove(invoice);
    public void AddReceipt(ClientReceipt receipt) => _db.ClientReceipts.Add(receipt);

    public void SetOriginalRowVersion(ClientInvoice invoice, byte[] rowVersion) =>
        _db.Entry(invoice).Property(i => i.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}