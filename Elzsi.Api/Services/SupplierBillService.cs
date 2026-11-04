using System.Globalization;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class SupplierBillService : ISupplierBillService
{
    private readonly ISupplierBillRepository _repo;
    private readonly IPurchaseOrderRepository _orders;
    private readonly IProcurementRepository _procurement;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public SupplierBillService(ISupplierBillRepository repo, IPurchaseOrderRepository orders, IProcurementRepository procurement,
        ICurrentUser user, IProjectAccessService access, IAuditService audit, IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo;
        _orders = orders;
        _procurement = procurement;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private static string Money(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    private async Task RequireManageAsync(CancellationToken ct)
    {
        if (!await _perms.HasAsync(Permissions.FinanceManage, ct)) throw new ForbiddenException();
    }

    private void Decorate(SupplierBillDto d, bool manage, bool pay)
    {
        var live = d.Status is SupplierBillStatus.Posted or SupplierBillStatus.PartiallyPaid;
        d.Outstanding = live ? d.GrandTotal - d.PaidAmount : 0m;
        d.IsOverdue = d.Outstanding > 0 && d.DueDate < IndiaTime.Today;

        var draft = d.Status == SupplierBillStatus.Draft;
        d.CanEdit = manage && draft;
        d.CanPost = d.CanEdit;
        d.CanDiscard = manage && draft;
        d.CanCancel = manage && d.Status == SupplierBillStatus.Posted;          // a posted bill with no payments
        d.CanPay = pay && live;
    }

    // ---------- read ----------

    public async Task<PagedResult<SupplierBillDto>> ListAsync(SupplierBillListQuery q, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var page = await _repo.SearchBillsAsync(_access.Scope(), q, ct);
        var pay = await _perms.HasAsync(Permissions.FinancePay, ct);
        foreach (var b in page.Items) Decorate(b, true, pay);
        return page;
    }

    public async Task<SupplierBillDto> GetAsync(long id, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var dto = await _repo.GetBillDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Bill not found.");
        Decorate(dto, true, await _perms.HasAsync(Permissions.FinancePay, ct));
        dto.Payments = await _repo.PaymentsOfBillAsync(id, ct);
        foreach (var p in dto.Payments) p.CanCancel = dto.CanPay || (p.Status == SupplierPaymentStatus.Posted && dto.Status != SupplierBillStatus.Cancelled && Pay(dto));
        return dto;
    }

    // A payment can be cancelled by someone who may pay, while it is still posted.
    private static bool Pay(SupplierBillDto d) => d.CanPay;

    // What can still be billed on an order: received, minus what is already on other bills.
    public async Task<List<BillableLineDto>> BillableAsync(long orderId, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var order = await _orders.GetEntityAsync(orderId, _access.Scope(), withLines: true, ct) ?? throw new NotFoundException("Purchase order not found.");

        var billed = await _repo.BilledQuantitiesAsync(order.Lines.Select(l => l.Id).ToList(), null, ct);
        var materials = await _procurement.GetMaterialsAsync(order.OrganizationId, order.Lines.Select(l => l.MaterialId).Distinct().ToList(), ct);

        return order.Lines.OrderBy(l => l.Id).Select(l =>
        {
            materials.TryGetValue(l.MaterialId, out var m);
            var already = billed.GetValueOrDefault(l.Id);
            return new BillableLineDto
            {
                PurchaseOrderLineId = l.Id,
                MaterialId = l.MaterialId,
                MaterialCode = m?.Code ?? "",
                MaterialName = m?.Name ?? "",
                UnitCode = m?.UnitCode ?? "",
                UnitDecimals = m?.UnitDecimals ?? 0,
                OrderedQuantity = l.OrderedQuantity,
                ReceivedQuantity = l.AcceptedQuantity,
                BilledQuantity = already,
                BillableQuantity = Math.Max(0m, l.AcceptedQuantity - already),
                UnitPrice = l.UnitPrice,
                TaxPercent = l.TaxPercent
            };
        }).ToList();
    }

    public async Task<PayablesDto> PayablesAsync(CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var rows = await _repo.PayablesAsync(_access.Scope(), ct);
        return new PayablesDto
        {
            Suppliers = rows,
            TotalOutstanding = rows.Sum(r => r.Outstanding),
            TotalOverdue = rows.Sum(r => r.Overdue),
            OpenBills = rows.Sum(r => r.OpenBills)
        };
    }

    // ---------- create / edit ----------

    public async Task<SupplierBillDto> CreateAsync(long orderId, CreateSupplierBillDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var orgId = _user.OrganizationId;
        var order = await _orders.GetEntityAsync(orderId, _access.Scope(), withLines: true, ct) ?? throw new NotFoundException("Purchase order not found.");
        CheckOrder(order, dto.BillDate);

        var invoice = dto.SupplierInvoiceNumber.Trim();
        if (await _repo.InvoiceExistsAsync(orgId, order.SupplierId, invoice, null, ct))
            throw new ConflictException($"This supplier already has a bill with the invoice number '{invoice}'.");

        var lines = await BuildLinesAsync(order, dto.Lines, null, ct);
        var number = await _numbers.NextAsync(orgId, "BL", ct);   // saved straight away, before the bill is added

        var now = DateTime.UtcNow;
        var bill = new SupplierBill
        {
            OrganizationId = orgId,
            BillNumber = $"BL-{number:D6}",
            SupplierInvoiceNumber = invoice,
            PurchaseOrderId = order.Id,
            ProjectId = order.ProjectId,
            SupplierId = order.SupplierId,
            BillDate = dto.BillDate,
            DueDate = dto.DueDate ?? dto.BillDate.AddDays(order.PaymentTermsDays),
            Notes = dto.Notes.ToNullIfBlank(),
            Status = SupplierBillStatus.Draft,
            CreatedBy = _user.UserId,
            Lines = lines
        };
        SetTotals(bill, lines);

        // Touching the order makes two bills for the same goods at the same moment collide: the second gets 409.
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        _repo.AddBill(bill);
        try
        {
            await _repo.SaveAsync(ct);                   // the unique index is the final guard against a duplicate invoice
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException($"This supplier already has a bill with the invoice number '{invoice}'.");
        }

        _audit.Record("SupplierBillCreated", "SupplierBill", bill.Id, null,
            new { bill.BillNumber, Invoice = invoice, order.PoNumber, bill.GrandTotal, Lines = lines.Count });
        await _repo.SaveAsync(ct);
        return await GetAsync(bill.Id, ct);
    }

    public async Task<SupplierBillDto> UpdateAsync(long id, UpdateSupplierBillDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var bill = await LoadAsync(id, withLines: true, ct);
        if (bill.Status != SupplierBillStatus.Draft)
            throw new BusinessRuleException($"Only a draft bill can be edited. This one is {bill.Status}.");

        var order = await _orders.GetEntityAsync(bill.PurchaseOrderId, _access.Scope(), withLines: true, ct) ?? throw new NotFoundException("Purchase order not found.");
        CheckOrder(order, dto.BillDate);

        var invoice = dto.SupplierInvoiceNumber.Trim();
        if (await _repo.InvoiceExistsAsync(bill.OrganizationId, bill.SupplierId, invoice, bill.Id, ct))
            throw new ConflictException($"This supplier already has a bill with the invoice number '{invoice}'.");

        var lines = await BuildLinesAsync(order, dto.Lines, bill.Id, ct);     // this bill's own quantities are free for itself

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(bill, dto.RowVersion);

        var now = DateTime.UtcNow;
        bill.SupplierInvoiceNumber = invoice;
        bill.BillDate = dto.BillDate;
        bill.DueDate = dto.DueDate ?? dto.BillDate.AddDays(order.PaymentTermsDays);
        bill.Notes = dto.Notes.ToNullIfBlank();
        bill.UpdatedAt = now;
        bill.UpdatedBy = _user.UserId;
        SetTotals(bill, lines);
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        // Change the lines in place (keeps their ids): update the ones that stay, remove the others, add the new ones.
        var wanted = lines.ToDictionary(l => l.PurchaseOrderLineId);
        foreach (var existing in bill.Lines.ToList())
        {
            if (wanted.TryGetValue(existing.PurchaseOrderLineId, out var w))
            {
                existing.Quantity = w.Quantity;
                existing.UnitPrice = w.UnitPrice;
                existing.TaxPercent = w.TaxPercent;
                existing.LineAmount = w.LineAmount;
                existing.TaxAmount = w.TaxAmount;
                existing.LineTotal = w.LineTotal;
                wanted.Remove(existing.PurchaseOrderLineId);
            }
            else
            {
                _repo.RemoveBillLine(existing);
            }
        }
        foreach (var w in wanted.Values) bill.Lines.Add(w);

        try
        {
            await _repo.SaveAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException($"This supplier already has a bill with the invoice number '{invoice}'.");
        }

        _audit.Record("SupplierBillUpdated", "SupplierBill", id, null, new { bill.BillNumber, bill.GrandTotal, Lines = lines.Count });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- post, cancel, discard ----------

    public async Task<SupplierBillDto> PostAsync(long id, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var bill = await LoadAsync(id, withLines: false, ct);
        if (bill.Status != SupplierBillStatus.Draft)
            throw new BusinessRuleException($"Only a draft bill can be posted. This one is {bill.Status}.");

        var now = DateTime.UtcNow;
        bill.Status = SupplierBillStatus.Posted;
        bill.PostedAt = now;
        bill.PostedBy = _user.UserId;
        bill.UpdatedAt = now;
        bill.UpdatedBy = _user.UserId;

        _audit.Record("SupplierBillPosted", "SupplierBill", id, null, new { bill.BillNumber, bill.GrandTotal, bill.DueDate });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<SupplierBillDto> CancelAsync(long id, CancelSupplierBillDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var bill = await LoadAsync(id, withLines: false, ct);
        switch (bill.Status)
        {
            case SupplierBillStatus.Draft:
                throw new BusinessRuleException("A draft bill is discarded, not cancelled.");
            case SupplierBillStatus.PartiallyPaid or SupplierBillStatus.Paid:
                throw new BusinessRuleException("This bill has payments. Cancel the payments first.");
            case SupplierBillStatus.Cancelled:
                throw new BusinessRuleException("This bill is already cancelled.");
        }

        var now = DateTime.UtcNow;
        bill.Status = SupplierBillStatus.Cancelled;
        bill.CancelledBy = _user.UserId;
        bill.CancelledAt = now;
        bill.CancelReason = dto.Reason.Trim();
        bill.UpdatedAt = now;
        bill.UpdatedBy = _user.UserId;

        _audit.Record("SupplierBillCancelled", "SupplierBill", id, null, new { bill.BillNumber, Reason = bill.CancelReason });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DiscardAsync(long id, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var bill = await LoadAsync(id, withLines: true, ct);
        if (bill.Status != SupplierBillStatus.Draft)
            throw new BusinessRuleException("Only a draft bill can be discarded. A posted bill is cancelled instead.");

        _audit.Record("SupplierBillDiscarded", "SupplierBill", id, new { bill.BillNumber, bill.GrandTotal }, null);
        _repo.RemoveBill(bill);                          // a draft has no payments and no history yet, so it is safe to remove
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    private async Task<SupplierBill> LoadAsync(long id, bool withLines, CancellationToken ct) =>
        await _repo.GetBillEntityAsync(id, _access.Scope(), withLines, ct) ?? throw new NotFoundException("Bill not found.");

    // A bill needs goods that were ordered: an approved order, or one that is already in delivery, finished or closed.
    private static void CheckOrder(PurchaseOrder order, DateOnly billDate)
    {
        if (order.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Cancelled)
            throw new BusinessRuleException(order.Status == PurchaseOrderStatus.Draft
                ? "This order is still a draft. A bill can only be recorded for an approved order."
                : "This order is cancelled, so it cannot be billed.");
        if (billDate < order.OrderDate)
            throw new BusinessRuleException($"The bill cannot be dated before the order ({order.OrderDate:dd MMM yyyy}).");
    }

    private static void SetTotals(SupplierBill bill, IReadOnlyCollection<SupplierBillLine> lines)
    {
        bill.SubTotal = lines.Sum(l => l.LineAmount);
        bill.TaxTotal = lines.Sum(l => l.TaxAmount);
        bill.GrandTotal = bill.SubTotal + bill.TaxTotal;
    }

    // THE MATCH: every line must be a line of THIS order, fit its unit, stay within what was received (minus other bills),
    // and be billed at no more than the order price. GST is the order line's GST.
    private async Task<List<SupplierBillLine>> BuildLinesAsync(PurchaseOrder order, IReadOnlyList<SupplierBillLineInput> input, long? excludeBillId, CancellationToken ct)
    {
        var orderLines = order.Lines.ToDictionary(l => l.Id);
        foreach (var i in input)
            if (!orderLines.ContainsKey(i.PurchaseOrderLineId))
                throw new BusinessRuleException("One of the lines does not belong to this purchase order.");

        var billed = await _repo.BilledQuantitiesAsync(input.Select(i => i.PurchaseOrderLineId).ToList(), excludeBillId, ct);
        var materials = await _procurement.GetMaterialsAsync(order.OrganizationId,
            input.Select(i => orderLines[i.PurchaseOrderLineId].MaterialId).Distinct().ToList(), ct);

        var result = new List<SupplierBillLine>();
        foreach (var i in input)
        {
            var ol = orderLines[i.PurchaseOrderLineId];
            if (!materials.TryGetValue(ol.MaterialId, out var m)) throw new BusinessRuleException("One of the materials does not exist.");

            if (!InventoryRules.ScaleOk(i.Quantity, m.UnitDecimals))
                throw new BusinessRuleException($"{m.Name} is counted in {m.UnitCode}, which allows {m.UnitDecimals} decimal place(s).");

            var already = billed.GetValueOrDefault(ol.Id);
            var left = ol.AcceptedQuantity - already;
            if (i.Quantity > left)
                throw new BusinessRuleException(
                    $"{m.Name}: only {Math.Max(0m, left):0.###} {m.UnitCode} can be billed (received {ol.AcceptedQuantity:0.###}, already billed {already:0.###}).");

            if (i.UnitPrice > ol.UnitPrice)
                throw new BusinessRuleException(
                    $"{m.Name}: the billed price {Money(i.UnitPrice)} is higher than the order price {Money(ol.UnitPrice)}. " +
                    "Ask the supplier for a corrected bill, or amend the order.");

            var (amount, tax, total) = PurchasingRules.LineAmounts(i.Quantity, i.UnitPrice, ol.TaxPercent);
            result.Add(new SupplierBillLine
            {
                OrganizationId = order.OrganizationId,
                PurchaseOrderLineId = ol.Id,
                MaterialId = ol.MaterialId,
                UnitId = ol.UnitId,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                TaxPercent = ol.TaxPercent,
                LineAmount = amount,
                TaxAmount = tax,
                LineTotal = total
            });
        }
        return result;
    }
}