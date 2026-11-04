using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

// Quotations are recorded and compared by the people with purchasing.manage (the admin).
public class QuotationService : IQuotationService
{
    private readonly IProcurementRepository _repo;
    private readonly ISupplierRepository _suppliers;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly INumberSequenceService _numbers;

    public QuotationService(IProcurementRepository repo, ISupplierRepository suppliers, ICurrentUser user,
        IProjectAccessService access, IAuditService audit, INumberSequenceService numbers)
    {
        _repo = repo;
        _suppliers = suppliers;
        _user = user;
        _access = access;
        _audit = audit;
        _numbers = numbers;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static void Decorate(QuotationDto d)
    {
        d.IsExpired = d.ValidUntil.HasValue && d.ValidUntil.Value < IndiaTime.Today;
        d.CoversAllLines = d.LinesQuoted == d.TotalLines;

        var open = d.PrStatus == PurchaseRequestStatus.Approved;
        d.CanEdit = open && d.Status == QuotationStatus.Received;
        d.CanDelete = d.CanEdit;
        d.CanSelect = open && d.Status == QuotationStatus.Received && !d.IsExpired;
        d.CanUnselect = open && d.Status == QuotationStatus.Selected;
    }

    private async Task<PurchaseRequest> LoadRequestAsync(long id, bool withLines, CancellationToken ct) =>
        await _repo.GetRequestEntityAsync(id, _access.Scope(), withLines, ct) ?? throw new NotFoundException("Purchase request not found.");

    private async Task<Quotation> LoadQuotationAsync(long id, bool withLines, CancellationToken ct) =>
        await _repo.GetQuotationEntityAsync(id, _access.Scope(), withLines, ct) ?? throw new NotFoundException("Quotation not found.");

    // ---------- read ----------

    public async Task<List<QuotationDto>> ListAsync(long requestId, CancellationToken ct)
    {
        await LoadRequestAsync(requestId, withLines: false, ct);                  // 404 if you may not see the request
        var items = await _repo.QuotationsForRequestAsync(requestId, _access.Scope(), ct);
        foreach (var q in items) Decorate(q);
        return items;
    }

    public async Task<QuotationDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetQuotationDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Quotation not found.");
        Decorate(dto);
        return dto;
    }

    // Side by side: every request line against every supplier, the lowest price per line,
    // and the cheapest quotation that covers all lines and has not expired.
    public async Task<ComparisonDto> CompareAsync(long requestId, CancellationToken ct)
    {
        var scope = _access.Scope();
        var request = await _repo.GetRequestDtoAsync(requestId, scope, ct) ?? throw new NotFoundException("Purchase request not found.");
        var quotes = await _repo.QuotationsForRequestAsync(requestId, scope, ct);
        foreach (var q in quotes) Decorate(q);

        var result = new ComparisonDto { PurchaseRequestId = request.Id, PrNumber = request.PrNumber, Status = request.Status };

        foreach (var q in quotes)
            result.Suppliers.Add(new ComparisonSupplierDto
            {
                QuotationId = q.Id,
                SupplierId = q.SupplierId,
                SupplierName = q.SupplierName,
                Status = q.Status,
                DeliveryDays = q.DeliveryDays,
                PaymentTermsDays = q.PaymentTermsDays,
                ValidUntil = q.ValidUntil,
                IsExpired = q.IsExpired,
                LinesQuoted = q.LinesQuoted,
                TotalLines = q.TotalLines,
                CoversAllLines = q.CoversAllLines,
                GrandTotal = q.GrandTotal
            });

        var eligible = result.Suppliers.Where(s => s.CoversAllLines && !s.IsExpired).ToList();
        if (eligible.Count > 0)
        {
            var min = eligible.Min(s => s.GrandTotal);
            foreach (var s in eligible.Where(s => s.GrandTotal == min)) s.IsCheapest = true;
            result.CheapestQuotationId = eligible.First(s => s.IsCheapest).QuotationId;
        }

        foreach (var line in request.Lines)
        {
            var row = new ComparisonLineDto
            {
                PurchaseRequestLineId = line.Id,
                MaterialCode = line.MaterialCode,
                MaterialName = line.MaterialName,
                UnitCode = line.UnitCode,
                Quantity = line.Quantity
            };

            foreach (var q in quotes)
            {
                var ql = q.Lines.FirstOrDefault(l => l.PurchaseRequestLineId == line.Id);
                row.Quotes.Add(new ComparisonQuoteDto
                {
                    QuotationId = q.Id,
                    SupplierId = q.SupplierId,
                    UnitPrice = ql?.UnitPrice,
                    TaxPercent = ql?.TaxPercent,
                    LineTotal = ql?.LineTotal
                });
            }

            var priced = row.Quotes.Where(x => x.LineTotal.HasValue).ToList();
            if (priced.Count > 0)
            {
                var min = priced.Min(x => x.LineTotal!.Value);
                foreach (var x in priced.Where(x => x.LineTotal == min)) x.IsLowest = true;
            }
            result.Lines.Add(row);
        }

        return result;
    }

    // ---------- create / edit ----------

    public async Task<QuotationDto> CreateAsync(long requestId, CreateQuotationDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var request = await LoadRequestAsync(requestId, withLines: true, ct);
        EnsureQuotable(request);

        var supplier = await _suppliers.GetEntityAsync(dto.SupplierId, orgId, ct)
                       ?? throw new BusinessRuleException("The selected supplier does not exist.");
        if (!supplier.IsActive) throw new BusinessRuleException($"{supplier.Name} is switched off.");

        if (await _repo.QuotationExistsAsync(request.Id, supplier.Id, null, ct))
            throw new ConflictException($"{supplier.Name} already has a quotation for this request. Edit it instead.");

        var lines = BuildLines(orgId, request, dto.Lines);
        var number = await _numbers.NextAsync(orgId, "QT", ct);   // saved straight away, before the quotation is added

        var quotation = new Quotation
        {
            OrganizationId = orgId,
            QuotationNumber = $"QT-{number:D6}",
            PurchaseRequestId = request.Id,
            SupplierId = supplier.Id,
            QuotationDate = dto.QuotationDate,
            ValidUntil = dto.ValidUntil,
            DeliveryDays = dto.DeliveryDays,
            PaymentTermsDays = dto.PaymentTermsDays ?? supplier.PaymentTermsDays,
            Notes = Clean(dto.Notes),
            Status = QuotationStatus.Received,
            CreatedBy = _user.UserId,
            Lines = lines
        };

        _repo.AddQuotation(quotation);
        try
        {
            await _repo.SaveAsync(ct);                   // the unique index is the final guard against a duplicate
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException($"{supplier.Name} already has a quotation for this request.");
        }

        _audit.Record("QuotationRecorded", "Quotation", quotation.Id, null,
            new { quotation.QuotationNumber, request.PrNumber, Supplier = supplier.Name, Lines = lines.Count });
        await _repo.SaveAsync(ct);
        return await GetAsync(quotation.Id, ct);
    }

    public async Task<QuotationDto> UpdateAsync(long id, UpdateQuotationDto dto, CancellationToken ct)
    {
        var quotation = await LoadQuotationAsync(id, withLines: true, ct);
        var request = await LoadRequestAsync(quotation.PurchaseRequestId, withLines: true, ct);
        EnsureQuotable(request);

        if (quotation.Status == QuotationStatus.Selected)
            throw new BusinessRuleException("This quotation is selected. Unselect it before editing.");

        var lines = BuildLines(quotation.OrganizationId, request, dto.Lines);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(quotation, dto.RowVersion);

        quotation.QuotationDate = dto.QuotationDate;
        quotation.ValidUntil = dto.ValidUntil;
        quotation.DeliveryDays = dto.DeliveryDays;
        quotation.PaymentTermsDays = dto.PaymentTermsDays;
        quotation.Notes = Clean(dto.Notes);
        quotation.UpdatedAt = DateTime.UtcNow;
        quotation.UpdatedBy = _user.UserId;

        // Change the lines in place (keeps their ids): update the ones that stay, remove the others, add the new ones.
        var wanted = lines.ToDictionary(l => l.PurchaseRequestLineId);
        foreach (var existing in quotation.Lines.ToList())
        {
            if (wanted.TryGetValue(existing.PurchaseRequestLineId, out var w))
            {
                existing.Quantity = w.Quantity;
                existing.UnitPrice = w.UnitPrice;
                existing.TaxPercent = w.TaxPercent;
                existing.LineAmount = w.LineAmount;
                existing.TaxAmount = w.TaxAmount;
                existing.LineTotal = w.LineTotal;
                wanted.Remove(existing.PurchaseRequestLineId);
            }
            else
            {
                _repo.RemoveQuotationLine(existing);
            }
        }
        foreach (var w in wanted.Values) quotation.Lines.Add(w);

        _audit.Record("QuotationUpdated", "Quotation", id, null, new { quotation.QuotationNumber, Lines = lines.Count });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- choose the winner ----------

    public async Task<QuotationDto> SelectAsync(long id, CancellationToken ct)
    {
        var quotation = await LoadQuotationAsync(id, withLines: false, ct);
        var request = await LoadRequestAsync(quotation.PurchaseRequestId, withLines: false, ct);
        EnsureQuotable(request);

        if (quotation.Status == QuotationStatus.Selected) return await GetAsync(id, ct);   // already selected

        if (quotation.ValidUntil.HasValue && quotation.ValidUntil.Value < IndiaTime.Today)
            throw new BusinessRuleException($"This quotation expired on {quotation.ValidUntil.Value:dd MMM yyyy}. Ask the supplier for a new one.");

        // Only one quotation can be selected for a request: the earlier choice goes back to "received".
        foreach (var other in await _repo.SelectedQuotationsAsync(request.Id, ct))
        {
            other.Status = QuotationStatus.Received;
            other.UpdatedAt = DateTime.UtcNow;
            other.UpdatedBy = _user.UserId;
        }

        quotation.Status = QuotationStatus.Selected;
        quotation.UpdatedAt = DateTime.UtcNow;
        quotation.UpdatedBy = _user.UserId;

        _audit.Record("QuotationSelected", "Quotation", id, null, new { quotation.QuotationNumber, request.PrNumber });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<QuotationDto> UnselectAsync(long id, CancellationToken ct)
    {
        var quotation = await LoadQuotationAsync(id, withLines: false, ct);
        var request = await LoadRequestAsync(quotation.PurchaseRequestId, withLines: false, ct);
        EnsureQuotable(request);

        if (quotation.Status != QuotationStatus.Selected) return await GetAsync(id, ct);

        quotation.Status = QuotationStatus.Received;
        quotation.UpdatedAt = DateTime.UtcNow;
        quotation.UpdatedBy = _user.UserId;

        _audit.Record("QuotationUnselected", "Quotation", id, null, new { quotation.QuotationNumber });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var quotation = await LoadQuotationAsync(id, withLines: true, ct);
        var request = await LoadRequestAsync(quotation.PurchaseRequestId, withLines: false, ct);
        EnsureQuotable(request);

        if (quotation.Status == QuotationStatus.Selected)
            throw new BusinessRuleException("This quotation is selected. Unselect it before deleting.");

        _audit.Record("QuotationDeleted", "Quotation", id, new { quotation.QuotationNumber, request.PrNumber }, null);
        _repo.RemoveQuotation(quotation);
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    // Quotations belong to a request that is approved and has not been ordered yet.
    private static void EnsureQuotable(PurchaseRequest request)
    {
        if (request.Status != PurchaseRequestStatus.Approved)
            throw new BusinessRuleException($"Quotations can only be recorded and changed for an approved request. This one is {request.Status}.");
    }

    // Every quoted line must be a line of THIS request. Quantity is taken from the request, never typed in.
    private static List<QuotationLine> BuildLines(long orgId, PurchaseRequest request, IReadOnlyList<QuotationLineInput> input)
    {
        var requestLines = request.Lines.ToDictionary(l => l.Id);
        var result = new List<QuotationLine>();

        foreach (var i in input)
        {
            if (!requestLines.TryGetValue(i.PurchaseRequestLineId, out var rl))
                throw new BusinessRuleException("One of the quoted lines does not belong to this purchase request.");

            var (amount, tax, total) = PurchasingRules.LineAmounts(rl.Quantity, i.UnitPrice, i.TaxPercent);
            result.Add(new QuotationLine
            {
                OrganizationId = orgId,
                PurchaseRequestLineId = rl.Id,
                MaterialId = rl.MaterialId,
                Quantity = rl.Quantity,
                UnitPrice = i.UnitPrice,
                TaxPercent = i.TaxPercent,
                LineAmount = amount,
                TaxAmount = tax,
                LineTotal = total
            });
        }
        return result;
    }
}