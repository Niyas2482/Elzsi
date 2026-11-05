using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

// A goods receipt, the stock it creates and the order it updates are saved in ONE save:
// all of it, or none of it.
public class GoodsReceiptService : IGoodsReceiptService
{
    private readonly IGoodsReceiptRepository _receipts;
    private readonly IPurchaseOrderRepository _orders;
    private readonly IStockRepository _stock;
    private readonly ISupplierBillRepository _bills;
    private readonly IStockLedger _ledger;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public GoodsReceiptService(IGoodsReceiptRepository receipts, IPurchaseOrderRepository orders, IStockRepository stock,
        ISupplierBillRepository bills, IStockLedger ledger, ICurrentUser user, IProjectAccessService access, IAuditService audit,
        IPermissionChecker perms, INumberSequenceService numbers)
    {
        _receipts = receipts;
        _orders = orders;
        _stock = stock;
        _bills = bills;
        _ledger = ledger;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private sealed record Caps(bool Receive, bool Approve);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.PurchasingReceive, ct),
        await _perms.HasAsync(Permissions.PurchasingApprove, ct));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static GoodsReceiptDto Decorate(GoodsReceiptDto d, Caps caps)
    {
        d.CanCancel = caps.Approve && d.Status == GoodsReceiptStatus.Posted && !d.ProjectCompleted
                      && d.PoStatus is PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received;
        return d;
    }

    // ---------- read ----------

    public async Task<PagedResult<GoodsReceiptDto>> ListAsync(GoodsReceiptListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var page = await _receipts.SearchAsync(_access.Scope(), q, ct);
        var caps = await GetCapsAsync(ct);
        foreach (var r in page.Items) Decorate(r, caps);
        return page;
    }

    public async Task<GoodsReceiptDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _receipts.GetDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Goods receipt not found.");
        return Decorate(dto, await GetCapsAsync(ct));
    }

    // ---------- receive goods ----------

    public async Task<GoodsReceiptResult> CreateAsync(long orderId, CreateGoodsReceiptDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Receive) throw new ForbiddenException();

        var orgId = _user.OrganizationId;

        // The same request key again: return what was posted the first time, post nothing new.
        if (dto.IdempotencyKey.HasValue)
        {
            var existingId = await _receipts.FindByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
            if (existingId.HasValue) return new GoodsReceiptResult(await GetAsync(existingId.Value, ct), false);
        }

        var order = await _orders.GetEntityAsync(orderId, _access.Scope(), withLines: true, ct)
                    ?? throw new NotFoundException("Purchase order not found.");   // another manager's order does not exist for him

        if (order.Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
            throw new BusinessRuleException(order.Status == PurchaseOrderStatus.Draft
                ? "This order is still a draft. Goods can only be received once it is approved."
                : $"Goods cannot be received on an order that is {order.Status}.");
        await EnsureProjectOpenAsync(order.ProjectId, ct);

        CheckDate(dto.ReceiptDate, order.OrderDate, caps.Approve);
        var location = await LoadLocationAsync(orgId, dto.LocationId, order, caps, ct);

        // ---- check every line before anything is changed ----
        var orderLines = order.Lines.ToDictionary(l => l.Id);
        var checkedLines = new List<(PurchaseOrderLine OrderLine, GoodsReceiptLineInput Input, MaterialInfo Material)>();

        foreach (var input in dto.Lines)
        {
            if (!orderLines.TryGetValue(input.PurchaseOrderLineId, out var orderLine))
                throw new BusinessRuleException("One of the lines does not belong to this order.");

            var material = await _stock.GetMaterialAsync(orgId, orderLine.MaterialId, ct)
                           ?? throw new BusinessRuleException("A material of this order no longer exists.");

            if (input.AcceptedQuantity > 0 && !material.IsActive)
                throw new BusinessRuleException($"{material.Name} is switched off. Switch it on before receiving it.");
            if (!InventoryRules.ScaleOk(input.AcceptedQuantity, material.UnitDecimals) || !InventoryRules.ScaleOk(input.RejectedQuantity, material.UnitDecimals))
                throw new BusinessRuleException($"{material.Name} is counted in {material.UnitCode}, which allows {material.UnitDecimals} decimal place(s).");

            var expected = orderLine.OrderedQuantity - orderLine.AcceptedQuantity;
            if (input.AcceptedQuantity > expected)
                throw new BusinessRuleException(expected <= 0
                    ? $"{material.Name} has already been fully received. Extra goods cannot be accepted."
                    : $"{material.Name}: only {expected:0.###} {material.UnitCode} are still expected (ordered {orderLine.OrderedQuantity:0.###}, already received {orderLine.AcceptedQuantity:0.###}).");

            checkedLines.Add((orderLine, input, material));
        }

        // The number is saved straight away, so it is taken before anything below is changed.
        var number = await _numbers.NextAsync(orgId, "GR", ct);

        var now = DateTime.UtcNow;
        var receipt = new GoodsReceipt
        {
            OrganizationId = orgId,
            GrnNumber = $"GR-{number:D6}",
            PurchaseOrderId = order.Id,
            ProjectId = order.ProjectId,
            LocationId = location.Id,
            ReceiptDate = dto.ReceiptDate,
            DeliveryNoteNumber = Clean(dto.DeliveryNoteNumber),
            Notes = Clean(dto.Notes),
            Status = GoodsReceiptStatus.Posted,
            IdempotencyKey = dto.IdempotencyKey,
            CreatedBy = _user.UserId
        };

        foreach (var (orderLine, input, material) in checkedLines)
        {
            var line = new GoodsReceiptLine
            {
                OrganizationId = orgId,
                PurchaseOrderLineId = orderLine.Id,
                MaterialId = orderLine.MaterialId,
                UnitId = orderLine.UnitId,
                AcceptedQuantity = input.AcceptedQuantity,
                RejectedQuantity = input.RejectedQuantity,
                RejectionReason = input.RejectedQuantity > 0 ? Clean(input.RejectionReason) : null,
                UnitCost = orderLine.UnitPrice
            };

            if (input.AcceptedQuantity > 0)
            {
                // The stock receipt, valued at the real purchase price (before GST).
                var movement = new StockMovement
                {
                    OrganizationId = orgId,
                    MaterialId = orderLine.MaterialId,
                    ProjectId = location.LocationType == LocationType.ProjectSite ? location.ProjectId : null,
                    DestinationLocationId = location.Id,
                    MovementType = MovementType.Receipt,
                    Quantity = input.AcceptedQuantity,
                    UnitId = orderLine.UnitId,
                    UnitCost = orderLine.UnitPrice,
                    TransactionDate = dto.ReceiptDate,
                    PostedAt = now,
                    Reference = receipt.GrnNumber,
                    ReferenceType = "GoodsReceipt",
                    CreatedBy = _user.UserId
                };
                await _ledger.ApplyAsync(movement, material.Name, null, location.Name, ct);
                line.StockMovement = movement;               // the real link: saved in the same save
            }

            orderLine.AcceptedQuantity += input.AcceptedQuantity;
            orderLine.RejectedQuantity += input.RejectedQuantity;
            receipt.Lines.Add(line);
        }

        order.Status = PurchaseOrderRules.StatusFromLines(order.Lines.Select(l => (l.OrderedQuantity, l.AcceptedQuantity)), order.Status);
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        _receipts.Add(receipt);
        try
        {
            // Receipt, stock movements, balances and the order are saved together: all of it or none of it.
            // If another person changed the same order line or balance a moment ago, the save fails with 409.
            await _receipts.SaveAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            if (dto.IdempotencyKey.HasValue)
            {
                var existingId = await _receipts.FindByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
                if (existingId.HasValue) return new GoodsReceiptResult(await GetAsync(existingId.Value, ct), false);
            }
            throw new ConflictException("Another stock change happened at the same moment. Please try again.");
        }

        _audit.Record("GoodsReceiptPosted", "GoodsReceipt", receipt.Id, null, new
        {
            receipt.GrnNumber,
            order.PoNumber,
            Store = location.Name,
            Date = receipt.ReceiptDate.ToString("yyyy-MM-dd"),
            receipt.DeliveryNoteNumber,
            Lines = checkedLines.Select(l => new { l.Material.Name, Accepted = l.Input.AcceptedQuantity, Rejected = l.Input.RejectedQuantity }).ToList()
        });
        await _receipts.SaveAsync(ct);

        return new GoodsReceiptResult(await GetAsync(receipt.Id, ct), true);
    }

    // ---------- cancel a wrong receipt: the stock is reversed ----------

    public async Task<GoodsReceiptDto> CancelAsync(long id, CancelGoodsReceiptDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Approve) throw new ForbiddenException("Only an approver can cancel a goods receipt.");

        var orgId = _user.OrganizationId;
        var scope = _access.Scope();
        var receipt = await _receipts.GetEntityAsync(id, scope, withLines: true, ct)
                      ?? throw new NotFoundException("Goods receipt not found.");
        if (receipt.Status != GoodsReceiptStatus.Posted)
            throw new BusinessRuleException("This receipt is already cancelled.");

        var order = await _orders.GetEntityAsync(receipt.PurchaseOrderId, scope, withLines: true, ct)
                    ?? throw new NotFoundException("Purchase order not found.");
        if (order.Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received))
            throw new BusinessRuleException($"The order is {order.Status}, so its receipts can no longer be cancelled.");
        await EnsureProjectOpenAsync(receipt.ProjectId, ct);

        var movementIds = receipt.Lines.Where(l => l.StockMovementId.HasValue).Select(l => l.StockMovementId!.Value).ToList();
        var originals = await _receipts.GetMovementsAsync(movementIds, ct);
        var locations = await _stock.GetLocationsAsync(orgId, new[] { receipt.LocationId }, ct);
        var locationName = locations.TryGetValue(receipt.LocationId, out var loc) ? loc.Name : "the store";

        foreach (var movementId in movementIds)
            if (await _stock.IsReversedAsync(movementId, ct))
                throw new ConflictException("The stock of this receipt has already been reversed.");

        // Goods that have been billed cannot be taken back: the bill would be for goods that were never received.
        var acceptedLines = receipt.Lines.Where(l => l.AcceptedQuantity > 0).ToList();
        var billed = await _bills.BilledQuantitiesAsync(acceptedLines.Select(l => l.PurchaseOrderLineId).ToList(), null, ct);
        foreach (var line in acceptedLines)
        {
            var orderLine = order.Lines.FirstOrDefault(l => l.Id == line.PurchaseOrderLineId)
                            ?? throw new NotFoundException("An order line of this receipt was not found.");
            var after = orderLine.AcceptedQuantity - line.AcceptedQuantity;
            var already = billed.GetValueOrDefault(line.PurchaseOrderLineId);
            if (already > after)
            {
                var name = line.StockMovementId is long mid && originals.TryGetValue(mid, out var om) ? om.Material.Name : "A material";
                throw new BusinessRuleException(
                    $"{name} has been billed ({already:0.###}). Cancelling this receipt would leave only {after:0.###} received. Cancel or reduce the bill first.");
            }
        }

        var reason = dto.Reason.Trim();
        var now = DateTime.UtcNow;

        foreach (var line in receipt.Lines)
        {
            var orderLine = order.Lines.FirstOrDefault(l => l.Id == line.PurchaseOrderLineId)
                            ?? throw new NotFoundException("An order line of this receipt was not found.");

            if (line.StockMovementId is long movementId)
            {
                var original = originals[movementId];

                // The mirror image of the receipt: the stock leaves the store again.
                // This is refused when the stock has already been used.
                var reversal = new StockMovement
                {
                    OrganizationId = orgId,
                    MaterialId = original.MaterialId,
                    ProjectId = original.ProjectId,
                    SourceLocationId = original.DestinationLocationId,
                    MovementType = MovementType.Reversal,
                    Quantity = original.Quantity,
                    UnitId = original.UnitId,
                    UnitCost = original.UnitCost,
                    TransactionDate = IndiaTime.Today,
                    PostedAt = now,
                    Reference = receipt.GrnNumber,
                    ReferenceType = "GoodsReceipt",
                    Reason = PurchaseOrderRules.Truncate($"Goods receipt {receipt.GrnNumber} cancelled: {reason}", 500),
                    ReversesMovementId = original.Id,
                    CreatedBy = _user.UserId
                };
                await _ledger.ApplyAsync(reversal, original.Material.Name, locationName, null, ct);
            }

            orderLine.AcceptedQuantity -= line.AcceptedQuantity;
            orderLine.RejectedQuantity -= line.RejectedQuantity;
        }

        receipt.Status = GoodsReceiptStatus.Cancelled;
        receipt.CancelledBy = _user.UserId;
        receipt.CancelledAt = now;
        receipt.CancelReason = reason;

        order.Status = PurchaseOrderRules.StatusFromLines(order.Lines.Select(l => (l.OrderedQuantity, l.AcceptedQuantity)), order.Status);
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        try
        {
            await _receipts.SaveAsync(ct);                  // reversals, balances, receipt and order: all of it or none of it
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException("This receipt was cancelled at the same moment by someone else.");
        }

        _audit.Record("GoodsReceiptCancelled", "GoodsReceipt", id, new { receipt.GrnNumber, order.PoNumber }, new { Reason = reason });
        await _receipts.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- private rules ----------

    private async Task EnsureProjectOpenAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its receipts cannot be changed.");
    }

    private static void CheckDate(DateOnly date, DateOnly orderDate, bool canOverride)
    {
        var today = IndiaTime.Today;
        if (date > today) throw new BusinessRuleException("The receipt date cannot be in the future.");
        if (date < orderDate) throw new BusinessRuleException($"The goods cannot be received before the order date ({orderDate:dd MMM yyyy}).");
        if (!canOverride && today.DayNumber - date.DayNumber > InventoryRules.WindowDays)
            throw new ForbiddenException($"Receipts older than {InventoryRules.WindowDays} days can only be entered by an admin.");
    }

    // A manager receives into his own project store. An admin may also receive into a warehouse.
    private async Task<LocationInfo> LoadLocationAsync(long orgId, long id, PurchaseOrder order, Caps caps, CancellationToken ct)
    {
        var found = await _stock.GetLocationsAsync(orgId, new[] { id }, ct);
        if (!found.TryGetValue(id, out var location)) throw new BusinessRuleException("The selected store does not exist.");
        if (!location.IsActive) throw new BusinessRuleException($"The store '{location.Name}' is switched off.");

        if (location.LocationType == LocationType.Warehouse)
        {
            if (!caps.Approve)
                throw new ForbiddenException("Only an admin can receive goods straight into a warehouse. Choose your project store.");
        }
        else if (location.ProjectId != order.ProjectId)
        {
            if (!_user.IsAdmin)
            {
                var mine = await _stock.ListIdsAsync(_access.ScopedProjectIds(), ct);
                if (!(location.ProjectId.HasValue && mine.Contains(location.ProjectId.Value)))
                    throw new NotFoundException("Store not found.");        // another manager's store does not exist for him
            }
            throw new BusinessRuleException("Choose a store of this order's project.");
        }

        return location;
    }
}